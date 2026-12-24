// Copyright (c) hippieZhou. All rights reserved.

using System.Globalization;
using System.IO.Compression;
using System.Xml;
using Lumio.Application.Contracts.Persistence;
using Lumio.Application.Contracts.Services;
using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Lumio.Infrastructure.Services;

/// <summary>
/// Streaming XMLTV EPG importer supporting plain <c>.xml</c> and gzipped <c>.xml.gz</c> feeds.
/// Filters programs to an active sliding window (now - 4h to now + 24h) to keep SQLite lean and fast.
/// </summary>
public sealed class XmltvEpgService : IEpgService
{
    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(25),
    };

    private static readonly string[] XmltvDateFormats =
    [
        "yyyyMMddHHmmss zzz",
        "yyyyMMddHHmmss zzzz",
        "yyyyMMddHHmmss",
        "yyyyMMddHHmm zzz",
        "yyyyMMddHHmm",
    ];

    private readonly IAppDbContextFactory _dbContextFactory;
    private readonly ILogger<XmltvEpgService> _logger;

    public XmltvEpgService(
        IAppDbContextFactory dbContextFactory,
        ILogger<XmltvEpgService> logger)
    {
        _dbContextFactory = dbContextFactory;
        _logger = logger;
    }

    public async Task<int> SyncFromUrlsAsync(string epgUrls, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(epgUrls))
        {
            return 0;
        }

        var urls = epgUrls
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) &&
                        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (urls.Count == 0)
        {
            return 0;
        }

        var now = DateTimeOffset.UtcNow;
        var windowStart = now.AddHours(-4);
        var windowEnd = now.AddHours(24);
        var parsedPrograms = new List<EpgProgram>();

        foreach (var url in urls)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await FetchAndParseSingleFeedAsync(url, windowStart, windowEnd, parsedPrograms, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to sync XMLTV EPG feed from {Url}", url);
            }
        }

        if (parsedPrograms.Count == 0)
        {
            return 0;
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // Replace stale EPG programs with the fresh window.
        var existing = await db.EpgPrograms.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (existing.Count > 0)
        {
            db.EpgPrograms.RemoveRange(existing);
        }

        await db.EpgPrograms.AddRangeAsync(parsedPrograms, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Synced {Count} XMLTV EPG programs.", parsedPrograms.Count);
        }

        return parsedPrograms.Count;
    }

    private static async Task FetchAndParseSingleFeedAsync(
        string url,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        List<EpgProgram> output,
        CancellationToken cancellationToken)
    {
        using var response = await SharedHttpClient
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            return;
        }

        await using var rawStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        var isGzip = url.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(response.Content.Headers.ContentType?.MediaType, "application/gzip", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(response.Content.Headers.ContentType?.MediaType, "application/x-gzip", StringComparison.OrdinalIgnoreCase);

        await using Stream xmlStream = isGzip
            ? new GZipStream(rawStream, CompressionMode.Decompress)
            : rawStream;

        var settings = new XmlReaderSettings
        {
            Async = true,
            DtdProcessing = DtdProcessing.Ignore,
            IgnoreComments = true,
            IgnoreWhitespace = true,
        };

        var channelNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        using var reader = XmlReader.Create(xmlStream, settings);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (reader.Name.Equals("channel", StringComparison.OrdinalIgnoreCase))
            {
                var id = reader.GetAttribute("id");
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                using var sub = reader.ReadSubtree();
                while (await sub.ReadAsync().ConfigureAwait(false))
                {
                    if (sub.NodeType == XmlNodeType.Element &&
                        sub.Name.Equals("display-name", StringComparison.OrdinalIgnoreCase))
                    {
                        var displayName = (await sub.ReadElementContentAsStringAsync().ConfigureAwait(false)).Trim();
                        if (!string.IsNullOrWhiteSpace(displayName) && !channelNames.ContainsKey(id))
                        {
                            channelNames[id] = displayName;
                        }
                    }
                }
            }
            else if (reader.Name.Equals("programme", StringComparison.OrdinalIgnoreCase))
            {
                var channelId = reader.GetAttribute("channel");
                var startRaw = reader.GetAttribute("start");
                var stopRaw = reader.GetAttribute("stop");

                if (string.IsNullOrWhiteSpace(channelId) ||
                    !TryParseXmltvTimestamp(startRaw, out var startTime) ||
                    !TryParseXmltvTimestamp(stopRaw, out var endTime) ||
                    endTime <= windowStart ||
                    startTime >= windowEnd)
                {
                    continue;
                }

                string? title = null;
                string? desc = null;

                using var sub = reader.ReadSubtree();
                while (await sub.ReadAsync().ConfigureAwait(false))
                {
                    if (sub.NodeType != XmlNodeType.Element)
                    {
                        continue;
                    }

                    if (title is null && sub.Name.Equals("title", StringComparison.OrdinalIgnoreCase))
                    {
                        title = (await sub.ReadElementContentAsStringAsync().ConfigureAwait(false)).Trim();
                    }
                    else if (desc is null && sub.Name.Equals("desc", StringComparison.OrdinalIgnoreCase))
                    {
                        desc = (await sub.ReadElementContentAsStringAsync().ConfigureAwait(false)).Trim();
                    }
                }

                if (string.IsNullOrWhiteSpace(title))
                {
                    continue;
                }

                channelNames.TryGetValue(channelId, out var channelName);
                output.Add(new EpgProgram
                {
                    Id = Guid.NewGuid(),
                    ChannelTvgId = channelId,
                    ChannelName = channelName ?? channelId,
                    Title = title,
                    Description = desc,
                    StartTime = startTime,
                    EndTime = endTime,
                });
            }
        }
    }

    private static bool TryParseXmltvTimestamp(string? raw, out DateTimeOffset result)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            result = default;
            return false;
        }

        var trimmed = raw.Trim();

        // Normalize "+0800" -> "+08:00" for DateTimeOffset.TryParseExact.
        if (trimmed.Length >= 5 && (trimmed[^5] == '+' || trimmed[^5] == '-'))
        {
            trimmed = $"{trimmed[..^2]}:{trimmed[^2..]}";
        }

        if (DateTimeOffset.TryParseExact(
                trimmed,
                XmltvDateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out result))
        {
            return true;
        }

        return DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out result);
    }
}
