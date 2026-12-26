// Copyright (c) hippieZhou. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using LibVLCSharp.Platforms.Windows;
using LibVLCSharp.Shared;
using Lumio.Application.Contracts.Services;
using Lumio.Domain.Options;
using Lumio.WinUI.Extensions;
using Lumio.WinUI.Helpers;
using Microsoft.Extensions.Logging;

namespace Lumio.WinUI.Services;

/// <summary>
/// Real WinUI 3 video playback engine backed by LibVLCSharp.WinUI (<see cref="VideoView"/> + D3D11 SwapChain).
/// Implements both <see cref="IPlaybackEngine"/> and <see cref="IPlaybackEngineService"/> with
/// thread-safe background initialization, per-stream enhancement injection, and safe reverse-order engine hot-reload.
/// </summary>
public sealed class LibVlcPlaybackEngine : IPlaybackEngine, IPlaybackEngineService
{
    private static int _coreInitialized;

    private readonly ISettingsRepository _settingsRepository;
    private readonly ILogger<LibVlcPlaybackEngine> _logger;

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Disposed asynchronously in background teardown to prevent deadlocking UI exit.")]
    private readonly SemaphoreSlim _opLock = new(1, 1);

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Disposed in reverse order via background teardown to prevent deadlocking UI exit.")]
    private LibVLC? _libVlc;

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Disposed in reverse order via background teardown to prevent deadlocking UI exit.")]
    private MediaPlayer? _mediaPlayer;
    private Media? _currentMedia;
    private VideoView? _attachedVideoView;
    private string[]? _attachedSwapChainOptions;
    private string? _pendingStreamUrl;
    private PlaybackEnhancementOptions _runningGlobalSnapshot = PlaybackEnhancementOptions.Default;
    private int _viewportWidth;
    private int _viewportHeight;
    private int? _lastVideoWidth;
    private VideoFillMode _fillMode = VideoFillMode.UniformToFill;
    private long _playGeneration;
    private volatile bool _awaitingNewMediaOpen;
    private volatile bool _hasVoutForCurrentMedia;
    private volatile bool _hasPresentedFrameForCurrentMedia;
    private volatile bool _isCurrentMediaPlaying;
    private bool _disposed;

    public LibVlcPlaybackEngine(
        ISettingsRepository settingsRepository,
        ILogger<LibVlcPlaybackEngine> logger)
    {
        _settingsRepository = settingsRepository;
        _logger = logger;
    }

    public PlaybackState State { get; private set; } = PlaybackState.Stopped;

    public double Volume { get; private set; } = 78;

    public bool IsMuted { get; private set; }

    public string? CurrentStreamUrl { get; private set; }

    public PlaybackEnhancementOptions CurrentOptions { get; private set; } = PlaybackEnhancementOptions.Default;

    public bool RequiresEngineRestart { get; private set; }

    public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;

    public event EventHandler<VideoFormatChangedEventArgs>? VideoFormatChanged;

    public event EventHandler<bool>? RequiresEngineRestartChanged;

    public async Task InitializeOptionsAsync(CancellationToken cancellationToken = default)
    {
        var loaded = await _settingsRepository
            .LoadPlaybackEnhancementAsync(cancellationToken)
            .ConfigureAwait(false);

        CurrentOptions = loaded;
        if (_libVlc is null)
        {
            _runningGlobalSnapshot = loaded;
            SetRequiresEngineRestart(false);
        }
        else
        {
            SetRequiresEngineRestart(loaded.RequiresEngineRestartComparedTo(_runningGlobalSnapshot));
        }
    }

    public async Task UpdateOptionsAsync(
        PlaybackEnhancementOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        CurrentOptions = options;
        await _settingsRepository
            .SavePlaybackEnhancementAsync(options, cancellationToken)
            .ConfigureAwait(false);

        if (_libVlc is not null)
        {
            SetRequiresEngineRestart(options.RequiresEngineRestartComparedTo(_runningGlobalSnapshot));
        }
    }

    /// <summary>
    /// Safely reloads the native LibVLC engine with updated global arguments using strict reverse-order disposal:
    /// 1. Stop MediaPlayer &amp; unbind VideoView.MediaPlayer = null
    /// 2. Dispose Media -&gt; MediaPlayer -&gt; LibVLC
    /// 3. Rebuild LibVLC &amp; MediaPlayer with new global args, re-bind UI, and resume current stream.
    /// </summary>
    public async Task ReloadEngineAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        var videoView = _attachedVideoView;
        var swapChainOptions = _attachedSwapChainOptions;
        if (videoView is null || swapChainOptions is null)
        {
            _runningGlobalSnapshot = CurrentOptions;
            SetRequiresEngineRestart(false);
            return;
        }

        var urlToResume = CurrentStreamUrl;
        var shouldResume = !string.IsNullOrWhiteSpace(urlToResume) &&
            State is PlaybackState.Playing or PlaybackState.Buffering or PlaybackState.Paused;

        TransitionTo(PlaybackState.Buffering, "正在重载播放引擎...");

        await _opLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            // 1. Stop MediaPlayer off UI thread before unbinding VideoView.
            await Task.Run(() =>
            {
                try
                {
                    _mediaPlayer?.Stop();
                }
                catch
                {
                    // Ignore stop errors during reload.
                }
            }, cancellationToken).ConfigureAwait(false);

            // 2. Unbind UI VideoView safely on UI thread BEFORE disposing native MediaPlayer/LibVLC.
            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                try
                {
                    videoView.ClearValue(VideoViewBase.MediaPlayerProperty);
                }
                catch
                {
                    // Safe to ignore if view was already unloaded.
                }
            }).ConfigureAwait(false);

            // 3. Reverse-order dispose + rebuild off UI thread.
            var snapshotToApply = CurrentOptions;
            var rebuiltPlayer = await Task.Run(() =>
            {
                DetachCurrentPlayerUnsafe();
                return CreateEngineAndPlayerUnsafe(swapChainOptions, snapshotToApply);
            }, cancellationToken).ConfigureAwait(false);

            _runningGlobalSnapshot = snapshotToApply;
            SetRequiresEngineRestart(false);

            // Re-bind new MediaPlayer on UI thread.
            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                if (!_disposed)
                {
                    videoView.MediaPlayer = rebuiltPlayer;
                }
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reload LibVLC engine");
            TransitionTo(PlaybackState.Error, $"重载播放引擎失败：{ex.Message}");
            return;
        }
        finally
        {
            _opLock.Release();
        }

        if (shouldResume && !string.IsNullOrWhiteSpace(urlToResume))
        {
            await PlayAsync(urlToResume, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            TransitionTo(PlaybackState.Stopped, "引擎已重载");
        }
    }

    /// <summary>
    /// Initializes LibVLC and attaches it to <see cref="VideoView"/> asynchronously off the UI thread.
    /// </summary>
    public async Task AttachVideoViewAsync(
        VideoView videoView,
        string[] swapChainOptions,
        double viewportWidth,
        double viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(videoView);

        if (_disposed)
        {
            return;
        }

        _attachedVideoView = videoView;
        _attachedSwapChainOptions = swapChainOptions;
        UpdateViewportDimensions(viewportWidth, viewportHeight);

        string? urlToPlay = null;

        await _opLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            var snapshotToApply = CurrentOptions;
            var createdPlayer = await Task.Run(() =>
            {
                if (Interlocked.Exchange(ref _coreInitialized, 1) == 0)
                {
                    Core.Initialize();
                }

                DetachCurrentPlayerUnsafe();
                return CreateEngineAndPlayerUnsafe(swapChainOptions, snapshotToApply);
            }).ConfigureAwait(false);

            _runningGlobalSnapshot = snapshotToApply;
            SetRequiresEngineRestart(CurrentOptions.RequiresEngineRestartComparedTo(_runningGlobalSnapshot));

            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                if (!_disposed)
                {
                    videoView.MediaPlayer = createdPlayer;
                }
            }).ConfigureAwait(false);

            urlToPlay = _pendingStreamUrl ?? CurrentStreamUrl;
            _pendingStreamUrl = null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize LibVLCSharp playback engine");
            TransitionTo(PlaybackState.Error, $"播放器引擎初始化失败：{ex.Message}");
            return;
        }
        finally
        {
            _opLock.Release();
        }

        if (!string.IsNullOrWhiteSpace(urlToPlay))
        {
            await PlayAsync(urlToPlay).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Updates the viewport aspect ratio so LibVLC center-crops (UniformToFill) without top/bottom black bars.
    /// </summary>
    public void UpdateViewportSize(double width, double height)
    {
        if (!UpdateViewportDimensions(width, height))
        {
            return;
        }

        var player = _mediaPlayer;
        if (player is not null && !_disposed)
        {
            _ = Task.Run(() => ApplyFillCrop(player));
        }
    }

    public async Task PlayAsync(string streamUrl, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(streamUrl);

        if (_disposed)
        {
            return;
        }

        var generation = Interlocked.Increment(ref _playGeneration);
        _awaitingNewMediaOpen = true;
        _hasVoutForCurrentMedia = false;
        _hasPresentedFrameForCurrentMedia = false;
        _isCurrentMediaPlaying = false;

        CurrentStreamUrl = streamUrl;
        _lastVideoWidth = null;
        TransitionTo(PlaybackState.Buffering, "正在连接直播流...");

        await _opLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed || generation != Volatile.Read(ref _playGeneration))
            {
                return;
            }

            if (_libVlc is null || _mediaPlayer is null)
            {
                _pendingStreamUrl = streamUrl;
                return;
            }

            var optionsSnapshot = CurrentOptions;
            var knownWidth = _lastVideoWidth;

            await Task.Run(() =>
            {
                if (_disposed || generation != Volatile.Read(ref _playGeneration))
                {
                    return;
                }

                var nextMedia = CreateMedia(_libVlc, streamUrl, optionsSnapshot, knownWidth);
                var previousMedia = _currentMedia;
                _currentMedia = nextMedia;

                _mediaPlayer.Volume = (int)Math.Round(Volume);
                _mediaPlayer.Mute = IsMuted;
                _mediaPlayer.Play(nextMedia);

                previousMedia?.Dispose();
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer request.
        }
        catch (Exception ex)
        {
            if (generation == Volatile.Read(ref _playGeneration))
            {
                _logger.LogError(ex, "Failed to start playback for {Url}", streamUrl);
                TransitionTo(PlaybackState.Error, $"播放失败：{ex.Message}");
            }
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task PauseAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || _mediaPlayer is null)
        {
            return;
        }

        await _opLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(() => _mediaPlayer?.SetPause(true), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task ResumeAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || _mediaPlayer is null)
        {
            return;
        }

        await _opLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var optionsSnapshot = CurrentOptions;
            var knownWidth = _lastVideoWidth;

            await Task.Run(() =>
            {
                if (_mediaPlayer is null)
                {
                    return;
                }

                if (_mediaPlayer.State == VLCState.Paused)
                {
                    _mediaPlayer.SetPause(false);
                }
                else if (!string.IsNullOrWhiteSpace(CurrentStreamUrl) && _libVlc is not null)
                {
                    var media = CreateMedia(_libVlc, CurrentStreamUrl, optionsSnapshot, knownWidth);
                    var previous = _currentMedia;
                    _currentMedia = media;
                    _mediaPlayer.Play(media);
                    previous?.Dispose();
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || _mediaPlayer is null)
        {
            return;
        }

        _ = Interlocked.Increment(ref _playGeneration);
        _awaitingNewMediaOpen = false;
        _hasVoutForCurrentMedia = false;
        _hasPresentedFrameForCurrentMedia = false;
        _isCurrentMediaPlaying = false;

        await _opLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(() => _mediaPlayer?.Stop(), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _opLock.Release();
        }
    }

    public void SetVolume(double volume)
    {
        Volume = Math.Clamp(volume, 0, 100);
        if (_mediaPlayer is { } player)
        {
            var intVolume = (int)Math.Round(Volume);
            _ = Task.Run(() =>
            {
                try
                {
                    player.Volume = intVolume;
                }
                catch
                {
                    // Ignore if player is being torn down.
                }
            });
        }
    }

    public void SetMuted(bool muted)
    {
        IsMuted = muted;
        if (_mediaPlayer is { } player)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    player.Mute = muted;
                }
                catch
                {
                    // Ignore if player is being torn down.
                }
            });
        }
    }

    public void SetFillMode(VideoFillMode fillMode)
    {
        _fillMode = fillMode;
        if (_mediaPlayer is { } player && !_disposed)
        {
            _ = Task.Run(() => ApplyFillCrop(player));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        var player = Interlocked.Exchange(ref _mediaPlayer, null);
        var media = Interlocked.Exchange(ref _currentMedia, null);
        var libVlc = Interlocked.Exchange(ref _libVlc, null);

        if (player is not null)
        {
            UnsubscribePlayerEvents(player);
        }

        // Release native LibVLC resources off the UI thread so hung network sockets never block app shutdown.
        _ = Task.Run(() =>
        {
            try
            {
                player?.Stop();
            }
            catch
            {
                // Ignore shutdown stop errors.
            }

            try
            {
                media?.Dispose();
                player?.Dispose();
                libVlc?.Dispose();
            }
            catch
            {
                // Ignore native teardown errors during shutdown.
            }
            finally
            {
                _opLock.Dispose();
            }
        });
    }

    private MediaPlayer CreateEngineAndPlayerUnsafe(
        string[] swapChainOptions,
        PlaybackEnhancementOptions enhancementOptions)
    {
        var globalArgs = enhancementOptions.BuildLibVlcGlobalArgs();
        var mergedOptions = new string[swapChainOptions.Length + globalArgs.Length];
        swapChainOptions.CopyTo(mergedOptions, 0);
        globalArgs.CopyTo(mergedOptions, swapChainOptions.Length);

        _libVlc = new LibVLC(enableDebugLogs: false, mergedOptions);
        _mediaPlayer = new MediaPlayer(_libVlc)
        {
            Volume = (int)Math.Round(Volume),
            Mute = IsMuted,
            Scale = 0,
        };

        SubscribePlayerEvents(_mediaPlayer);
        return _mediaPlayer;
    }

    private static Media CreateMedia(
        LibVLC libVlc,
        string streamUrl,
        PlaybackEnhancementOptions options,
        int? videoWidth)
    {
        var media = Uri.TryCreate(streamUrl, UriKind.Absolute, out var uri)
            ? new Media(libVlc, uri)
            : new Media(libVlc, streamUrl, FromType.FromPath);

        options.ApplyToMedia(media, videoWidth);
        return media;
    }

    private bool UpdateViewportDimensions(double width, double height)
    {
        var w = (int)Math.Round(width);
        var h = (int)Math.Round(height);
        if (w <= 0 || h <= 0 || (w == _viewportWidth && h == _viewportHeight))
        {
            return false;
        }

        _viewportWidth = w;
        _viewportHeight = h;
        return true;
    }

    private void ApplyFillCrop(MediaPlayer player)
    {
        var w = _viewportWidth;
        var h = _viewportHeight;
        if (_disposed)
        {
            return;
        }

        try
        {
            player.Scale = 0;
            switch (_fillMode)
            {
                case VideoFillMode.Uniform:
                    player.CropGeometry = null;
                    player.AspectRatio = null;
                    break;
                case VideoFillMode.Fill when w > 0 && h > 0:
                    player.CropGeometry = null;
                    player.AspectRatio = $"{w}:{h}";
                    break;
                case VideoFillMode.UniformToFill when w > 0 && h > 0:
                    player.AspectRatio = null;
                    player.CropGeometry = $"{w}:{h}";
                    break;
            }
        }
        catch
        {
            // Ignore transient state errors while vout is initializing.
        }
    }

    private void SubscribePlayerEvents(MediaPlayer player)
    {
        player.Opening += OnPlayerOpening;
        player.Buffering += OnPlayerBuffering;
        player.Playing += OnPlayerPlaying;
        player.Paused += OnPlayerPaused;
        player.Stopped += OnPlayerStopped;
        player.EndReached += OnPlayerEndReached;
        player.EncounteredError += OnPlayerEncounteredError;
        player.Vout += OnPlayerVout;
        player.TimeChanged += OnPlayerTimeChanged;
    }

    private void UnsubscribePlayerEvents(MediaPlayer player)
    {
        player.Opening -= OnPlayerOpening;
        player.Buffering -= OnPlayerBuffering;
        player.Playing -= OnPlayerPlaying;
        player.Paused -= OnPlayerPaused;
        player.Stopped -= OnPlayerStopped;
        player.EndReached -= OnPlayerEndReached;
        player.EncounteredError -= OnPlayerEncounteredError;
        player.Vout -= OnPlayerVout;
        player.TimeChanged -= OnPlayerTimeChanged;
    }

    private void DetachCurrentPlayerUnsafe()
    {
        if (_mediaPlayer is not null)
        {
            UnsubscribePlayerEvents(_mediaPlayer);
            try
            {
                _mediaPlayer.Stop();
            }
            catch
            {
                // Ignore shutdown stop errors.
            }
        }

        // Strict reverse disposal order: Media -> MediaPlayer -> LibVLC.
        _currentMedia?.Dispose();
        _currentMedia = null;

        _mediaPlayer?.Dispose();
        _mediaPlayer = null;

        _libVlc?.Dispose();
        _libVlc = null;
    }

    private void OnPlayerOpening(object? sender, EventArgs e)
    {
        _awaitingNewMediaOpen = false;
        _hasVoutForCurrentMedia = false;
        _hasPresentedFrameForCurrentMedia = false;
        _isCurrentMediaPlaying = false;
        TransitionTo(PlaybackState.Buffering, "正在连接直播流...");
    }

    private void OnPlayerBuffering(object? sender, MediaPlayerBufferingEventArgs e)
    {
        if (_awaitingNewMediaOpen)
        {
            return;
        }

        if (e.Cache < 100f)
        {
            TransitionTo(PlaybackState.Buffering, $"正在缓冲 {(int)MathF.Round(e.Cache)}%...");
        }
        else
        {
            _isCurrentMediaPlaying = true;
            if (_hasVoutForCurrentMedia && _hasPresentedFrameForCurrentMedia)
            {
                TransitionTo(PlaybackState.Playing, "直播中");
            }
            else
            {
                ScheduleRevealFallback(Volatile.Read(ref _playGeneration), delayMs: _hasVoutForCurrentMedia ? 300 : 1200);
            }
        }
    }

    private void OnPlayerPlaying(object? sender, EventArgs e)
    {
        if (_awaitingNewMediaOpen)
        {
            return;
        }

        _isCurrentMediaPlaying = true;
        SyncFormatAndFillAsync();

        if (_hasVoutForCurrentMedia && _hasPresentedFrameForCurrentMedia)
        {
            TransitionTo(PlaybackState.Playing, "直播中");
        }
        else
        {
            ScheduleRevealFallback(Volatile.Read(ref _playGeneration), delayMs: _hasVoutForCurrentMedia ? 300 : 1200);
        }
    }

    private void OnPlayerVout(object? sender, MediaPlayerVoutEventArgs e)
    {
        if (_awaitingNewMediaOpen)
        {
            return;
        }

        if (e.Count > 0)
        {
            _hasVoutForCurrentMedia = true;
            SyncFormatAndFillAsync();

            if (_isCurrentMediaPlaying && _hasPresentedFrameForCurrentMedia)
            {
                TransitionTo(PlaybackState.Playing, "直播中");
            }
            else
            {
                // Ensure streams with broken PTS timestamps still reveal promptly after vout is ready.
                ScheduleRevealFallback(Volatile.Read(ref _playGeneration), delayMs: 300);
            }
        }
    }

    private void OnPlayerTimeChanged(object? sender, MediaPlayerTimeChangedEventArgs e)
    {
        if (_awaitingNewMediaOpen || _hasPresentedFrameForCurrentMedia)
        {
            return;
        }

        if (_hasVoutForCurrentMedia && e.Time > 0)
        {
            _hasPresentedFrameForCurrentMedia = true;
            SyncFormatAndFillAsync();
            if (_isCurrentMediaPlaying || State == PlaybackState.Buffering)
            {
                TransitionTo(PlaybackState.Playing, "直播中");
            }
        }
    }

    private void OnPlayerPaused(object? sender, EventArgs e)
    {
        if (_awaitingNewMediaOpen)
        {
            return;
        }

        TransitionTo(PlaybackState.Paused, "已暂停");
    }

    private void OnPlayerStopped(object? sender, EventArgs e)
    {
        if (_awaitingNewMediaOpen)
        {
            return;
        }

        _isCurrentMediaPlaying = false;
        _hasVoutForCurrentMedia = false;
        _hasPresentedFrameForCurrentMedia = false;
        TransitionTo(PlaybackState.Stopped, "已停止");
    }

    private void OnPlayerEndReached(object? sender, EventArgs e)
    {
        if (_awaitingNewMediaOpen)
        {
            return;
        }

        _isCurrentMediaPlaying = false;
        TransitionTo(PlaybackState.Stopped, "直播流已结束");
    }

    private void OnPlayerEncounteredError(object? sender, EventArgs e)
    {
        if (_awaitingNewMediaOpen)
        {
            return;
        }

        _isCurrentMediaPlaying = false;
        _logger.LogWarning("LibVLC encountered playback error for {Url}", CurrentStreamUrl);
        TransitionTo(PlaybackState.Error, "流媒体播放失败，请尝试切换频道或线路");
    }

    private void ScheduleRevealFallback(long generation, int delayMs)
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(delayMs).ConfigureAwait(false);
            if (_disposed ||
                generation != Volatile.Read(ref _playGeneration) ||
                _awaitingNewMediaOpen ||
                !_isCurrentMediaPlaying ||
                State != PlaybackState.Buffering)
            {
                return;
            }

            _hasPresentedFrameForCurrentMedia = true;
            SyncFormatAndFillAsync();
            TransitionTo(PlaybackState.Playing, "直播中");
        });
    }

    private void SyncFormatAndFillAsync()
    {
        var player = _mediaPlayer;
        if (player is null)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            ApplyFillCrop(player);

            try
            {
                uint width = 0;
                uint height = 0;
                if (player.Size(0, ref width, ref height) && width > 0 && height > 0)
                {
                    _lastVideoWidth = (int)width;
                    var fps = player.Fps;
                    VideoFormatChanged?.Invoke(this, new VideoFormatChangedEventArgs(width, height, fps));
                }
            }
            catch
            {
                // Ignore transient query errors while media is switching.
            }
        });
    }

    private void SetRequiresEngineRestart(bool value)
    {
        if (RequiresEngineRestart == value)
        {
            return;
        }

        RequiresEngineRestart = value;
        RequiresEngineRestartChanged?.Invoke(this, value);
    }

    private void TransitionTo(PlaybackState next, string? message = null)
    {
        State = next;
        StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(next, CurrentStreamUrl, message));
    }
}
