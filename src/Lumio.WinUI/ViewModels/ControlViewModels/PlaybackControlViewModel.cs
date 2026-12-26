// Copyright (c) hippieZhou. All rights reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.WinUI;
using Lumio.Application.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Settings;
using Lumio.WinUI.Contracts.ViewModels;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Microsoft.UI.Xaml;

namespace Lumio.WinUI.ViewModels.ControlViewModels;

/// <summary>
/// Manages live stream playback state, audio volume/mute, stream line switching,
/// video fill modes, live clock elapsed tracking, and theater titlebar status publishing.
/// </summary>
public sealed partial class PlaybackControlViewModel : ViewModelBase
{
    private readonly IPlaylistService? _playlistService;
    private readonly IPlaybackVolumeSettings? _playbackVolumeSettings;
    private readonly ILastPlayedChannelSettings? _lastPlayedChannelSettings;
    private readonly IPlaybackEngine? _playbackEngine;
    private readonly IPlaybackEngineService? _playbackEngineService;
    private readonly IChannelLatencyService? _channelLatencyService;
    private readonly IMessenger? _messenger;
    private TimeSpan _liveElapsed = TimeSpan.Zero;
    private bool _volumeInitialized;

    public PlaybackControlViewModel(
        IPlaylistService playlistService,
        IPlaybackVolumeSettings playbackVolumeSettings,
        ILastPlayedChannelSettings lastPlayedChannelSettings,
        IPlaybackEngine playbackEngine,
        IPlaybackEngineService playbackEngineService,
        IChannelLatencyService channelLatencyService,
        IMessenger messenger)
    {
        _playlistService = playlistService;
        _playbackVolumeSettings = playbackVolumeSettings;
        _lastPlayedChannelSettings = lastPlayedChannelSettings;
        _playbackEngine = playbackEngine;
        _playbackEngineService = playbackEngineService;
        _channelLatencyService = channelLatencyService;
        _messenger = messenger;

        _playbackEngine.StateChanged += OnPlaybackStateChanged;
        _playbackEngine.VideoFormatChanged += OnVideoFormatChanged;
    }

    public ObservableCollection<StreamLineOption> AvailableLines { get; } = [];

    public VideoFillMode[] AvailableFillModes { get; } = Enum.GetValues<VideoFillMode>();

    [ObservableProperty]
    public partial VideoFillMode SelectedFillMode { get; set; } = VideoFillMode.UniformToFill;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentChannelStatusText))]
    public partial ChannelItemViewModel? CurrentChannel { get; set; }

    partial void OnCurrentChannelChanged(ChannelItemViewModel? value) => PublishHeaderStatus();

    [ObservableProperty]
    public partial StreamLineOption? CurrentLine { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayPauseGlyph))]
    [NotifyPropertyChangedFor(nameof(PlayPauseToolTip))]
    public partial bool IsPlaying { get; set; }

    [ObservableProperty]
    public partial bool IsVideoActive { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LoadingOverlayVisibility))]
    public partial bool IsBuffering { get; set; }

    [ObservableProperty]
    public partial string BufferingMessage { get; set; } = "Player_BufferingDefault".GetLocalized();

    [ObservableProperty]
    public partial bool HasPlaybackError { get; set; }

    [ObservableProperty]
    public partial string PlaybackErrorMessage { get; set; } = "Player_ErrorDefault".GetLocalized();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeGlyph))]
    public partial double Volume { get; set; } = 78;

    partial void OnVolumeChanged(double value)
    {
        if (value > 0 && IsMuted)
        {
            IsMuted = false;
        }

        _playbackEngine?.SetVolume(value);
        if (_volumeInitialized && _playbackVolumeSettings is not null)
        {
            _ = _playbackVolumeSettings.SetVolumeAsync(value);
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeGlyph))]
    public partial bool IsMuted { get; set; }

    partial void OnIsMutedChanged(bool value)
    {
        _playbackEngine?.SetMuted(value);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentChannelStatusText))]
    public partial string LiveElapsedText { get; set; } = "00:00:00";

    [ObservableProperty]
    public partial string ActiveLineLabel { get; set; } = "线路 1 (24ms)";

    [ObservableProperty]
    public partial string ActiveQualityLabel { get; set; } = "1080P 60fps";

    partial void OnActiveQualityLabelChanged(string value) => PublishHeaderStatus();

    public string CurrentChannelStatusText => CurrentChannel is null
        ? $"Lumio 映流 • LIVE {LiveElapsedText}"
        : $"{CurrentChannel.Name} • LIVE {LiveElapsedText}";

    public string PlayPauseGlyph => IsPlaying ? "\uE769" : "\uE768";

    public string PlayPauseToolTip => IsPlaying
        ? "Capsule_PauseToolTip".GetLocalized()
        : "Capsule_PlayToolTip".GetLocalized();

    public string VolumeGlyph
    {
        get
        {
            if (IsMuted || Volume <= 0.5)
            {
                return "\uE74F";
            }

            if (Volume < 35)
            {
                return "\uE993";
            }

            if (Volume < 70)
            {
                return "\uE994";
            }

            return "\uE995";
        }
    }

    public Visibility LoadingOverlayVisibility => IsBuffering ? Visibility.Visible : Visibility.Collapsed;

    public async Task RestoreSavedVolumeAsync()
    {
        if (_playbackVolumeSettings is not null)
        {
            var savedVolume = _playbackVolumeSettings.Volume;
            await UIHelper.ExecuteOnUIThreadAsync(() => Volume = savedVolume).ConfigureAwait(false);
        }

        _volumeInitialized = true;
    }

    public void ApplyActiveChannelSnapshot(ChannelItemViewModel? active)
    {
        if (active is not null)
        {
            CurrentChannel = active;
            _lastPlayedChannelSettings?.TrackCurrentChannel(active.Id);
            AvailableLines.Clear();
            foreach (var line in active.Lines)
            {
                AvailableLines.Add(line);
            }

            CurrentLine = AvailableLines.FirstOrDefault();
            ActiveLineLabel = CurrentLine?.DisplayLabel ?? $"线路 1 ({active.LatencyMs}ms)";
            ActiveQualityLabel = CurrentLine?.QualityLabel ?? active.QualityDisplay;
        }
        else
        {
            CurrentChannel = null;
            AvailableLines.Clear();
            CurrentLine = null;
            ActiveLineLabel = "Player_NoLine".GetLocalized();
            ActiveQualityLabel = "--";
        }
    }

    public async Task PlayCurrentChannelIfAvailableAsync()
    {
        if (CurrentChannel is null || _playbackEngine is null)
        {
            return;
        }

        _liveElapsed = TimeSpan.Zero;
        await UIHelper.ExecuteOnUIThreadAsync(() => LiveElapsedText = "00:00:00").ConfigureAwait(false);
        await _playbackEngine.PlayAsync(CurrentChannel.StreamUrl).ConfigureAwait(false);
    }

    public async Task<Guid?> PlayChannelAsync(ChannelItemViewModel channel)
    {
        if (CurrentChannel?.Id == channel.Id && !HasPlaybackError && (IsPlaying || IsBuffering))
        {
            return null;
        }

        Guid? recordedPreviousId = null;
        if (CurrentChannel is { } previous &&
            previous.Id != channel.Id &&
            _playlistService is not null &&
            _liveElapsed.TotalSeconds >= 5)
        {
            var watchedSeconds = (int)_liveElapsed.TotalSeconds;
            var previousLine = CurrentLine?.Name ?? "线路 1";
            _ = _playlistService.RecordPlaybackAsync(previous.Id, previous.Name, previousLine, watchedSeconds);
            recordedPreviousId = previous.Id;
        }

        CurrentChannel = channel;
        _lastPlayedChannelSettings?.TrackCurrentChannel(channel.Id);
        AvailableLines.Clear();
        foreach (var line in channel.Lines)
        {
            AvailableLines.Add(line);
        }

        CurrentLine = AvailableLines.FirstOrDefault();
        ActiveLineLabel = CurrentLine?.DisplayLabel ?? $"线路 1 ({channel.LatencyMs}ms)";
        ActiveQualityLabel = CurrentLine?.QualityLabel ?? channel.QualityDisplay;
        IsVideoActive = false;
        IsBuffering = true;
        HasPlaybackError = false;
        BufferingMessage = string.Format(CultureInfo.CurrentCulture, "Player_SwitchingChannelFormat".GetLocalized(), channel.Name);
        _liveElapsed = TimeSpan.Zero;
        LiveElapsedText = "00:00:00";

        if (AvailableLines.Count > 1)
        {
            ProbeAvailableLinesLatency(channel);
        }

        var streamUrl = CurrentLine?.StreamUrl ?? channel.StreamUrl;
        if (_playbackEngine is not null)
        {
            await _playbackEngine.PlayAsync(streamUrl);
        }
        else
        {
            IsBuffering = true;
            await Task.Delay(450);
            IsBuffering = false;
            IsPlaying = true;
        }

        return recordedPreviousId;
    }

    public async Task StopAsync()
    {
        if (_playbackEngine is not null)
        {
            await _playbackEngine.StopAsync().ConfigureAwait(false);
        }
    }

    public void TickLiveClock()
    {
        if (!IsPlaying || IsBuffering)
        {
            return;
        }

        _liveElapsed = _liveElapsed.Add(TimeSpan.FromSeconds(1));
        LiveElapsedText = _liveElapsed.ToString(@"hh\:mm\:ss");
    }

    public void UpdateActiveChannelLatency(Guid channelId, int latencyMs)
    {
        if (CurrentChannel is null || CurrentChannel.Id != channelId)
        {
            return;
        }

        var lineName = CurrentLine?.Name ?? "Player_DefaultLineName".GetLocalized();
        ActiveLineLabel = latencyMs switch
        {
            > 0 => $"{lineName} ({latencyMs}ms)",
            < 0 => $"{lineName} ({"Channel_LatencyTimeout".GetLocalized()})",
            _ => lineName,
        };
        PublishHeaderStatus();
    }

    public void Detach()
    {
        // Record final watch session if the active channel was watched for at least 5 seconds.
        if (CurrentChannel is { } active &&
            _playlistService is not null &&
            _liveElapsed.TotalSeconds >= 5)
        {
            var watchedSeconds = (int)_liveElapsed.TotalSeconds;
            var lineName = CurrentLine?.Name ?? "线路 1";
            _ = _playlistService.RecordPlaybackAsync(active.Id, active.Name, lineName, watchedSeconds);
        }

        if (_playbackEngine is not null)
        {
            _playbackEngine.StateChanged -= OnPlaybackStateChanged;
            _playbackEngine.VideoFormatChanged -= OnVideoFormatChanged;
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task RetryCurrentChannelAsync()
    {
        if (CurrentChannel is null)
        {
            return;
        }

        var streamUrl = CurrentLine?.StreamUrl ?? CurrentChannel.StreamUrl;
        if (string.IsNullOrWhiteSpace(streamUrl))
        {
            return;
        }

        IsVideoActive = false;
        IsBuffering = true;
        HasPlaybackError = false;
        BufferingMessage = string.Format(CultureInfo.CurrentCulture, "Player_ReconnectingFormat".GetLocalized(), CurrentChannel.Name);
        _liveElapsed = TimeSpan.Zero;
        LiveElapsedText = "00:00:00";

        if (_playbackEngine is not null)
        {
            await _playbackEngine.PlayAsync(streamUrl);
        }
    }

    [RelayCommand]
    private async Task TogglePlayPauseAsync()
    {
        if (IsPlaying)
        {
            IsPlaying = false;
            if (_playbackEngine is not null)
            {
                await _playbackEngine.PauseAsync();
            }
        }
        else
        {
            IsPlaying = true;
            if (_playbackEngine is not null)
            {
                await _playbackEngine.ResumeAsync();
            }
        }
    }

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SwitchLineAsync(StreamLineOption? line)
    {
        if (line is null)
        {
            return;
        }

        CurrentLine = line;
        ActiveLineLabel = line.DisplayLabel;
        ActiveQualityLabel = line.QualityLabel;

        if (CurrentChannel is not null)
        {
            CurrentChannel.LatencyMs = line.LatencyMs;
        }

        IsVideoActive = false;
        IsBuffering = true;
        HasPlaybackError = false;
        BufferingMessage = string.Format(CultureInfo.CurrentCulture, "Player_SwitchingLineFormat".GetLocalized(), line.Name);

        if (_playbackEngine is not null)
        {
            await _playbackEngine.PlayAsync(line.StreamUrl);
        }
    }

    [RelayCommand]
    private void SelectFillMode(VideoFillMode fillMode)
    {
        SelectedFillMode = fillMode;
        _playbackEngine?.SetFillMode(fillMode);
    }

    private void ProbeAvailableLinesLatency(ChannelItemViewModel channel)
    {
        if (_channelLatencyService is null || AvailableLines.Count <= 1)
        {
            return;
        }

        var linesSnapshot = AvailableLines.ToList();
        var userAgent = _playbackEngineService?.CurrentOptions.CustomUserAgent;
        var channelId = channel.Id;

        _ = Task.Run(async () =>
        {
            try
            {
                await _channelLatencyService.ProbeBatchAsync(
                    linesSnapshot.Select(l => l.StreamUrl),
                    result =>
                    {
                        _ = UIHelper.ExecuteOnUIThreadAsync(() =>
                        {
                            if (CurrentChannel?.Id != channelId)
                            {
                                return;
                            }

                            for (var i = 0; i < AvailableLines.Count; i++)
                            {
                                var line = AvailableLines[i];
                                if (!string.Equals(line.StreamUrl, result.StreamUrl, StringComparison.Ordinal))
                                {
                                    continue;
                                }

                                var updated = line with { LatencyMs = result.LatencyMs };
                                AvailableLines[i] = updated;
                                if (CurrentLine is not null &&
                                    string.Equals(CurrentLine.StreamUrl, result.StreamUrl, StringComparison.Ordinal))
                                {
                                    CurrentLine = updated;
                                    ActiveLineLabel = updated.DisplayLabel;
                                }
                            }
                        });
                    },
                    userAgent: userAgent,
                    forceRefresh: false,
                    maxConcurrency: 4).ConfigureAwait(false);
            }
            catch
            {
                // Non-fatal background line probe.
            }
        });
    }

    private void OnPlaybackStateChanged(object? sender, PlaybackStateChangedEventArgs e)
    {
        _ = UIHelper.ExecuteOnUIThreadAsync(() =>
        {
            IsBuffering = e.State == PlaybackState.Buffering;
            IsPlaying = e.State == PlaybackState.Playing;
            IsVideoActive = e.State is PlaybackState.Playing or PlaybackState.Paused;
            HasPlaybackError = e.State == PlaybackState.Error;

            if (!string.IsNullOrWhiteSpace(e.Message))
            {
                BufferingMessage = e.Message;
                if (e.State == PlaybackState.Error)
                {
                    PlaybackErrorMessage = e.Message;
                }
            }
            else if (e.State == PlaybackState.Error)
            {
                PlaybackErrorMessage = "Player_ErrorDefault".GetLocalized();
            }
        });
    }

    private void OnVideoFormatChanged(object? sender, VideoFormatChangedEventArgs e)
    {
        _ = UIHelper.ExecuteOnUIThreadAsync(() =>
        {
            ActiveQualityLabel = e.QualityLabel;
        });
    }

    private void PublishHeaderStatus()
    {
        if (_messenger is null)
        {
            return;
        }

        if (CurrentChannel is null)
        {
            _messenger.Send(new TheaterHeaderStatusMessage("Lumio"));
            return;
        }

        var parts = new List<string>(4)
        {
            "Lumio",
            CurrentChannel.Name,
        };

        if (!string.IsNullOrWhiteSpace(ActiveQualityLabel) && ActiveQualityLabel != "--")
        {
            parts.Add(ActiveQualityLabel);
        }

        if (CurrentChannel.LatencyMs > 0)
        {
            parts.Add($"{CurrentChannel.LatencyMs}ms");
        }

        _messenger.Send(new TheaterHeaderStatusMessage(string.Join(" • ", parts)));
    }
}
