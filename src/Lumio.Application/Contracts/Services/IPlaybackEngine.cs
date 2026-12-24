// Copyright (c) hippieZhou. All rights reserved.

using System.ComponentModel;

namespace Lumio.Application.Contracts.Services;

public enum VideoFillMode
{
    [Description("全幅填充")]
    UniformToFill,

    [Description("原始比例")]
    Uniform,

    [Description("拉伸铺满")]
    Fill,
}

public enum PlaybackState
{
    Stopped,
    Buffering,
    Playing,
    Paused,
    Error,
}

public sealed class PlaybackStateChangedEventArgs : EventArgs
{
    public PlaybackStateChangedEventArgs(PlaybackState state, string? streamUrl, string? message = null)
    {
        State = state;
        StreamUrl = streamUrl;
        Message = message;
    }

    public PlaybackState State { get; }

    public string? StreamUrl { get; }

    public string? Message { get; }
}

public sealed class VideoFormatChangedEventArgs : EventArgs
{
    public VideoFormatChangedEventArgs(uint width, uint height, float fps)
    {
        Width = width;
        Height = height;
        Fps = fps;
    }

    public uint Width { get; }

    public uint Height { get; }

    public float Fps { get; }

    public string QualityLabel
    {
        get
        {
            var res = Height switch
            {
                >= 2100 => "4K",
                >= 1400 => "2K",
                >= 1000 => "1080P",
                >= 700 => "720P",
                >= 480 => "480P",
                > 0 => $"{Height}P",
                _ => "LIVE",
            };

            return Fps >= 1f
                ? $"{res} {(int)MathF.Round(Fps)}fps"
                : res;
        }
    }
}

/// <summary>
/// Abstraction over the underlying video playback engine (e.g. LibVLCSharp SwapChainPanel).
/// </summary>
public interface IPlaybackEngine : IDisposable
{
    PlaybackState State { get; }

    double Volume { get; }

    bool IsMuted { get; }

    string? CurrentStreamUrl { get; }

    event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;

    event EventHandler<VideoFormatChangedEventArgs>? VideoFormatChanged;

    Task PlayAsync(string streamUrl, CancellationToken cancellationToken = default);

    Task PauseAsync(CancellationToken cancellationToken = default);

    Task ResumeAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    void SetVolume(double volume);

    void SetMuted(bool muted);

    void SetFillMode(VideoFillMode fillMode);
}
