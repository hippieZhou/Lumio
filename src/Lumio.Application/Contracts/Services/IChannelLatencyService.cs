// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Result of probing a channel stream URL for network responsiveness.
/// LatencyMs &gt; 0 indicates measured response time in milliseconds;
/// 0 indicates protocol cannot be probed (e.g. UDP/RTP multicast);
/// -1 indicates timeout or unreachable stream.
/// </summary>
public sealed record ChannelLatencyProbeResult(
    string StreamUrl,
    int LatencyMs,
    bool IsReachable);

/// <summary>
/// Measures per-channel stream latency (HTTP TTFB / TCP handshake) with concurrency throttling and TTL caching.
/// </summary>
public interface IChannelLatencyService : IDisposable
{
    bool TryGetCachedLatency(string streamUrl, out int latencyMs);

    Task<ChannelLatencyProbeResult> ProbeAsync(
        string streamUrl,
        string? userAgent = null,
        bool forceRefresh = false,
        CancellationToken cancellationToken = default);

    Task ProbeBatchAsync(
        IEnumerable<string> streamUrls,
        Action<ChannelLatencyProbeResult> onResult,
        string? userAgent = null,
        bool forceRefresh = false,
        int maxConcurrency = 8,
        CancellationToken cancellationToken = default);

    void ClearCache();
}
