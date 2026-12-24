// Copyright (c) hippieZhou. All rights reserved.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using Lumio.Application.Contracts.Services;
using Lumio.Domain.Options;

namespace Lumio.Infrastructure.Services;

/// <summary>
/// Lightweight IPTV stream latency prober using HTTP <see cref="HttpCompletionOption.ResponseHeadersRead"/> (TTFB)
/// and TCP handshake fallback for RTSP/RTMP streams, with bounded concurrency and in-memory TTL caching.
/// </summary>
public sealed class ChannelLatencyService : IChannelLatencyService
{
    private const int DefaultTimeoutMs = 2500;
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);
    private readonly SocketsHttpHandler _httpHandler;
    private readonly HttpClient _httpClient;
    private bool _disposed;

    public ChannelLatencyService()
    {
        _httpHandler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectTimeout = TimeSpan.FromMilliseconds(DefaultTimeoutMs),
            MaxConnectionsPerServer = 4,
            UseCookies = false,
        };

        _httpClient = new HttpClient(_httpHandler, disposeHandler: false)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    public bool TryGetCachedLatency(string streamUrl, out int latencyMs)
    {
        if (!string.IsNullOrWhiteSpace(streamUrl) &&
            _cache.TryGetValue(streamUrl, out var entry) &&
            DateTimeOffset.UtcNow - entry.MeasuredAt <= CacheTtl)
        {
            latencyMs = entry.LatencyMs;
            return true;
        }

        latencyMs = 0;
        return false;
    }

    public async Task<ChannelLatencyProbeResult> ProbeAsync(
        string streamUrl,
        string? userAgent = null,
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(streamUrl))
        {
            return new ChannelLatencyProbeResult(string.Empty, -1, false);
        }

        if (!forceRefresh && TryGetCachedLatency(streamUrl, out var cachedMs))
        {
            return new ChannelLatencyProbeResult(streamUrl, cachedMs, cachedMs >= 0);
        }

        if (!Uri.TryCreate(streamUrl, UriKind.Absolute, out var uri))
        {
            return RecordResult(streamUrl, -1, false);
        }

        if (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
            uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return await ProbeHttpTtfbAsync(streamUrl, uri, userAgent, cancellationToken).ConfigureAwait(false);
        }

        if (uri.Scheme.Equals("rtsp", StringComparison.OrdinalIgnoreCase) ||
            uri.Scheme.Equals("rtmp", StringComparison.OrdinalIgnoreCase) ||
            uri.Scheme.Equals("mms", StringComparison.OrdinalIgnoreCase))
        {
            return await ProbeTcpHandshakeAsync(streamUrl, uri, cancellationToken).ConfigureAwait(false);
        }

        if (uri.Scheme.Equals("udp", StringComparison.OrdinalIgnoreCase) ||
            uri.Scheme.Equals("rtp", StringComparison.OrdinalIgnoreCase))
        {
            return RecordResult(streamUrl, 0, true);
        }

        return RecordResult(streamUrl, -1, false);
    }

    public async Task ProbeBatchAsync(
        IEnumerable<string> streamUrls,
        Action<ChannelLatencyProbeResult> onResult,
        string? userAgent = null,
        bool forceRefresh = false,
        int maxConcurrency = 8,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(streamUrls);
        ArgumentNullException.ThrowIfNull(onResult);

        var distinctUrls = streamUrls
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (distinctUrls.Count == 0)
        {
            return;
        }

        using var throttler = new SemaphoreSlim(Math.Clamp(maxConcurrency, 1, 16));
        var tasks = new List<Task>(distinctUrls.Count);

        foreach (var url in distinctUrls)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (!forceRefresh && TryGetCachedLatency(url, out var cachedMs))
            {
                onResult(new ChannelLatencyProbeResult(url, cachedMs, cachedMs >= 0));
                continue;
            }

            try
            {
                await throttler.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var targetUrl = url;
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var result = await ProbeAsync(targetUrl, userAgent, forceRefresh, cancellationToken)
                        .ConfigureAwait(false);
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        onResult(result);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Cancelled by newer batch or shutdown.
                }
                finally
                {
                    throttler.Release();
                }
            }, CancellationToken.None));
        }

        if (tasks.Count > 0)
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
    }

    public void ClearCache() => _cache.Clear();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _httpClient.Dispose();
        _httpHandler.Dispose();
    }

    private async Task<ChannelLatencyProbeResult> ProbeHttpTtfbAsync(
        string streamUrl,
        Uri uri,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultTimeoutMs);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        var ua = string.IsNullOrWhiteSpace(userAgent)
            ? PlaybackEnhancementOptions.DefaultUserAgent
            : userAgent.Trim();
        request.Headers.TryAddWithoutValidation("User-Agent", ua);
        request.Headers.TryAddWithoutValidation("Accept", "*/*");
        request.Headers.ConnectionClose = true;

        var sw = Stopwatch.StartNew();
        try
        {
            using var response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);
            sw.Stop();

            var statusCode = (int)response.StatusCode;
            if (statusCode is >= 200 and < 400)
            {
                var elapsedMs = Math.Max(1, (int)sw.ElapsedMilliseconds);
                return RecordResult(streamUrl, elapsedMs, true);
            }

            return RecordResult(streamUrl, -1, false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return RecordResult(streamUrl, -1, false);
        }
    }

    private async Task<ChannelLatencyProbeResult> ProbeTcpHandshakeAsync(
        string streamUrl,
        Uri uri,
        CancellationToken cancellationToken)
    {
        var port = uri.Port > 0
            ? uri.Port
            : uri.Scheme.Equals("rtsp", StringComparison.OrdinalIgnoreCase) ? 554 : 1935;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultTimeoutMs);

        using var client = new TcpClient();
        var sw = Stopwatch.StartNew();
        try
        {
            await client.ConnectAsync(uri.Host, port, timeoutCts.Token).ConfigureAwait(false);
            sw.Stop();
            var elapsedMs = Math.Max(1, (int)sw.ElapsedMilliseconds);
            return RecordResult(streamUrl, elapsedMs, true);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return RecordResult(streamUrl, -1, false);
        }
    }

    private ChannelLatencyProbeResult RecordResult(string streamUrl, int latencyMs, bool isReachable)
    {
        _cache[streamUrl] = new CacheEntry(latencyMs, DateTimeOffset.UtcNow);
        return new ChannelLatencyProbeResult(streamUrl, latencyMs, isReachable);
    }

    private readonly record struct CacheEntry(int LatencyMs, DateTimeOffset MeasuredAt);
}
