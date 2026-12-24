// Copyright (c) hippieZhou. All rights reserved.

using System.ComponentModel;
using System.Globalization;

namespace Lumio.Domain.Options;

/// <summary>
/// Deinterlacing strategy for interlaced broadcast TV streams (e.g. 1080i50).
/// </summary>
public enum DeinterlaceModeOption
{
    [Description("关闭")]
    Off = 0,

    [Description("自动检测")]
    Auto = 1,

    [Description("强制 50fps 倍频平滑 (Yadif2x)")]
    Yadif2x = 2,
}

/// <summary>
/// Network buffering preset balancing channel-switch speed against weak-network jitter.
/// </summary>
public enum NetworkBufferPreset
{
    [Description("极速切台 (500ms)")]
    FastSwitch = 500,

    [Description("均衡默认 (1000ms)")]
    Balanced = 1000,

    [Description("弱网抗抖 (2000ms)")]
    AntiJitter = 2000,
}

/// <summary>
/// Strongly-typed configuration for LibVLC built-in high-performance decoding,
/// video/audio enhancement filters, and IPTV network buffering.
/// Clearly separates engine-level global args (requiring LibVLC restart) from per-media stream args.
/// </summary>
public sealed record PlaybackEnhancementOptions
{
    public const string DefaultUserAgent = "Lavf/58.76.100";
    public const double MinSharpenStrength = 0.05;
    public const double MaxSharpenStrength = 0.30;
    public const double DefaultSharpenStrength = 0.12;
    public const int UltraHdWidthThreshold = 3840;

    // ------------------------------------------------------------------
    // Engine-level global properties (changes require LibVLC reload)
    // ------------------------------------------------------------------

    public bool EnableHardwareDecoding { get; init; } = true;

    public bool EnableVolumeNormalization { get; init; }

    public string CustomUserAgent { get; init; } = DefaultUserAgent;

    // ------------------------------------------------------------------
    // Media-stream-level properties (injected dynamically per Media)
    // ------------------------------------------------------------------

    public DeinterlaceModeOption DeinterlaceMode { get; init; } = DeinterlaceModeOption.Auto;

    public bool EnableSharpen { get; init; }

    public double SharpenStrength { get; init; } = DefaultSharpenStrength;

    public NetworkBufferPreset BufferPreset { get; init; } = NetworkBufferPreset.Balanced;

    public bool EnableHttpReconnect { get; init; } = true;

    public static PlaybackEnhancementOptions Default => new();

    /// <summary>
    /// Returns true if any engine-level global option differs from <paramref name="runningSnapshot"/>.
    /// </summary>
    public bool RequiresEngineRestartComparedTo(PlaybackEnhancementOptions runningSnapshot)
    {
        ArgumentNullException.ThrowIfNull(runningSnapshot);

        return EnableHardwareDecoding != runningSnapshot.EnableHardwareDecoding ||
               EnableVolumeNormalization != runningSnapshot.EnableVolumeNormalization ||
               !string.Equals(
                   NormalizeUserAgent(CustomUserAgent),
                   NormalizeUserAgent(runningSnapshot.CustomUserAgent),
                   StringComparison.Ordinal);
    }

    /// <summary>
    /// Builds global command-line arguments passed when creating the native LibVLC instance.
    /// Always enables Direct3D11 hardware video output and blending.
    /// </summary>
    public string[] BuildLibVlcGlobalArgs()
    {
        var args = new List<string>
        {
            "--vout=direct3d11",
            "--direct3d11-hw-blending",
            "--ipv4-timeout=5000",
            "--no-osd",
            EnableHardwareDecoding ? "--avcodec-hw=d3d11va" : "--avcodec-hw=none",
        };

        var userAgent = NormalizeUserAgent(CustomUserAgent);
        if (!string.IsNullOrEmpty(userAgent))
        {
            args.Add($"--http-user-agent={userAgent}");
        }

        if (EnableVolumeNormalization)
        {
            args.Add("--audio-filter=compressor");
            args.Add("--compressor-rms-peak=0.2");
            args.Add("--compressor-attack=25");
            args.Add("--compressor-release=100");
            args.Add("--compressor-threshold=-15");
            args.Add("--compressor-ratio=4.0");
            args.Add("--compressor-makeup-gain=7.0");
        }

        return [.. args];
    }

    /// <summary>
    /// Builds per-stream media options applied when creating a LibVLC <c>Media</c> object.
    /// Automatically skips CPU sharpen filtering when <paramref name="videoWidth"/> indicates a 4K stream (&gt;= 3840).
    /// </summary>
    public IReadOnlyList<string> BuildMediaOptions(int? videoWidth = null)
    {
        var networkCachingMs = (int)BufferPreset;
        var liveCachingMs = Math.Min(networkCachingMs, 500);

        var options = new List<string>
        {
            $":network-caching={networkCachingMs}",
            $":live-caching={liveCachingMs}",
            ":clock-jitter=0",
            ":clock-synchro=0",
        };

        if (EnableHttpReconnect)
        {
            options.Add(":http-reconnect");
        }

        switch (DeinterlaceMode)
        {
            case DeinterlaceModeOption.Off:
                options.Add(":deinterlace=0");
                break;
            case DeinterlaceModeOption.Auto:
                options.Add(":deinterlace=-1");
                options.Add(":deinterlace-mode=yadif2x");
                break;
            case DeinterlaceModeOption.Yadif2x:
                options.Add(":deinterlace=1");
                options.Add(":deinterlace-mode=yadif2x");
                break;
        }

        // 4K safety guard: skip CPU software sharpen filter on 4K streams to prevent frame drops.
        var is4KStream = videoWidth.HasValue && videoWidth.Value >= UltraHdWidthThreshold;
        if (EnableSharpen && !is4KStream)
        {
            var clampedStrength = Math.Clamp(SharpenStrength, MinSharpenStrength, MaxSharpenStrength);
            options.Add(":video-filter=sharpen");
            options.Add($":sharpen-sigma={clampedStrength.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        return options;
    }

    private static string NormalizeUserAgent(string? userAgent)
        => string.IsNullOrWhiteSpace(userAgent) ? DefaultUserAgent : userAgent.Trim();
}
