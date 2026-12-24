// Copyright (c) hippieZhou. All rights reserved.

using System.Globalization;
using Lumio.Application.Contracts.Persistence;
using Lumio.Application.Contracts.Services;
using Lumio.Application.Messages;
using Lumio.Application.Models;
using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lumio.Application.Services;

public sealed class PlaylistService : IPlaylistService
{
    private readonly IAppDbContextFactory _dbContextFactory;
    private readonly IM3uParser _m3uParser;
    private readonly IEpgMatcher _epgMatcher;
    private readonly IEpgService? _epgService;
    private readonly IAppEventPublisher? _eventPublisher;

    public PlaylistService(
        IAppDbContextFactory dbContextFactory,
        IM3uParser m3uParser,
        IEpgMatcher epgMatcher,
        IEpgService? epgService = null,
        IAppEventPublisher? eventPublisher = null)
    {
        _dbContextFactory = dbContextFactory;
        _m3uParser = m3uParser;
        _epgMatcher = epgMatcher;
        _epgService = epgService;
        _eventPublisher = eventPublisher;
    }

    public async Task<IReadOnlyList<ChannelSnapshotDto>> GetChannelsAsync(
        Guid? subscriptionSourceId = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Channels
            .AsNoTracking()
            .Include(c => c.Group)
            .AsQueryable();

        if (subscriptionSourceId.HasValue)
        {
            query = query.Where(c => c.SubscriptionSourceId == subscriptionSourceId.Value);
        }

        var channels = await query
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var programs = await db.EpgPrograms
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = DateTimeOffset.Now;
        var results = new List<ChannelSnapshotDto>(channels.Count);

        foreach (var channel in channels)
        {
            var (programTitle, progress) = _epgMatcher.MatchCurrentProgram(channel, programs, now);
            var lines = ParseLines(channel);

            results.Add(new ChannelSnapshotDto(
                channel.Id,
                channel.Name,
                string.IsNullOrWhiteSpace(channel.ShortCode) ? BuildShortCode(channel.Name) : channel.ShortCode,
                channel.BadgeColorHex,
                channel.LogoUrl,
                channel.Group?.Key ?? "all",
                channel.Group?.Name ?? "全部",
                channel.StreamUrl,
                lines,
                channel.Resolution,
                channel.Fps,
                channel.LatencyMs,
                channel.IsFavorite,
                channel.Is4KHdr,
                programTitle,
                progress));
        }

        return results;
    }

    public async Task<int> ImportM3uAsync(
        string m3uContent,
        Guid? subscriptionSourceId = null,
        CancellationToken cancellationToken = default)
    {
        var playlist = _m3uParser.ParseWithMetadata(m3uContent);
        if (playlist.Channels.Count == 0)
        {
            return 0;
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var favoriteUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var favoriteNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (subscriptionSourceId.HasValue)
        {
            var oldChannels = await db.Channels
                .Where(c => c.SubscriptionSourceId == subscriptionSourceId.Value)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var old in oldChannels)
            {
                if (old.IsFavorite)
                {
                    favoriteUrls.Add(old.StreamUrl);
                    favoriteNames.Add(old.Name);
                }
            }

            if (oldChannels.Count > 0)
            {
                db.Channels.RemoveRange(oldChannels);
            }
        }

        var existingGroups = await db.ChannelGroups.ToListAsync(cancellationToken).ConfigureAwait(false);
        var groupByName = existingGroups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);

        var maxOrder = await db.Channels
            .Where(c => !subscriptionSourceId.HasValue || c.SubscriptionSourceId != subscriptionSourceId.Value)
            .Select(c => (int?)c.SortOrder)
            .MaxAsync(cancellationToken)
            .ConfigureAwait(false) ?? 0;

        // Merge same-name channels into a single Channel entry with multi-line BackupStreamsRaw.
        var mergedGroups = new List<(ParsedM3uChannel Primary, List<string> Urls)>();
        var mergedByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in playlist.Channels)
        {
            var normalizedName = item.Name.Trim();
            if (string.IsNullOrWhiteSpace(normalizedName) || string.IsNullOrWhiteSpace(item.StreamUrl))
            {
                continue;
            }

            if (mergedByName.TryGetValue(normalizedName, out var existingIndex))
            {
                var urls = mergedGroups[existingIndex].Urls;
                if (!urls.Contains(item.StreamUrl, StringComparer.Ordinal))
                {
                    urls.Add(item.StreamUrl);
                }
            }
            else
            {
                mergedByName[normalizedName] = mergedGroups.Count;
                mergedGroups.Add((item, [item.StreamUrl]));
            }
        }

        var addedCount = 0;

        foreach (var (item, urls) in mergedGroups)
        {
            var (groupKey, groupName) = ResolveGroup(item.GroupTitle, item.Name);

            if (!groupByName.TryGetValue(groupName, out var group))
            {
                group = new ChannelGroup
                {
                    Id = Guid.NewGuid(),
                    Key = groupKey,
                    Name = groupName,
                    SortOrder = groupByName.Count + 1,
                };
                db.ChannelGroups.Add(group);
                groupByName[groupName] = group;
            }

            var is4K = item.Name.Contains("4K", StringComparison.OrdinalIgnoreCase) ||
                       item.Name.Contains("HDR", StringComparison.OrdinalIgnoreCase);
            var qualityLabel = is4K ? "4K HDR 50fps" : "1080P 50fps";

            string? backupStreamsRaw = null;
            if (urls.Count > 1)
            {
                var lineEntries = new List<string>(urls.Count);
                for (var i = 0; i < urls.Count; i++)
                {
                    lineEntries.Add($"线路 {i + 1}|{urls[i]}|0|{qualityLabel}");
                }

                backupStreamsRaw = string.Join(';', lineEntries);
            }

            var channel = new Channel
            {
                Id = Guid.NewGuid(),
                Name = item.Name.Trim(),
                ShortCode = BuildShortCode(item.Name),
                BadgeColorHex = is4K ? "#0284C7" : "#2563EB",
                LogoUrl = item.LogoUrl,
                StreamUrl = urls[0],
                BackupStreamsRaw = backupStreamsRaw,
                TvgId = item.TvgId,
                TvgName = item.TvgName,
                Resolution = is4K ? "4K HDR" : "1080P",
                Fps = 50,
                LatencyMs = 0,
                IsFavorite = urls.Any(favoriteUrls.Contains) || favoriteNames.Contains(item.Name.Trim()),
                Is4KHdr = is4K,
                SortOrder = ++maxOrder,
                GroupId = group.Id,
                SubscriptionSourceId = subscriptionSourceId,
            };

            db.Channels.Add(channel);
            addedCount++;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Kick off background XMLTV EPG sync if the M3U header advertised url-tvg / x-tvg-url.
        if (!string.IsNullOrWhiteSpace(playlist.EpgUrl) && _epgService is not null)
        {
            _ = SyncEpgInBackgroundAsync(playlist.EpgUrl);
        }

        return addedCount;
    }

    public async Task ToggleFavoriteAsync(Guid channelId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var channel = await db.Channels.FirstOrDefaultAsync(c => c.Id == channelId, cancellationToken).ConfigureAwait(false);
        if (channel is null)
        {
            return;
        }

        channel.IsFavorite = !channel.IsFavorite;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RecordPlaybackAsync(
        Guid channelId,
        string channelName,
        string lineName,
        int durationSeconds,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        db.PlaybackHistories.Add(new PlaybackHistory
        {
            Id = Guid.NewGuid(),
            ChannelId = channelId,
            ChannelName = channelName,
            LineName = lineName,
            WatchedAt = DateTimeOffset.UtcNow,
            DurationSeconds = Math.Max(0, durationSeconds),
        });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Guid>> GetRecentChannelIdsAsync(
        int limit = 30,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // SQLite does not support ORDER BY on DateTimeOffset; order on client side.
        var histories = await db.PlaybackHistories
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return histories
            .OrderByDescending(h => h.WatchedAt)
            .Select(h => h.ChannelId)
            .Distinct()
            .Take(Math.Max(1, limit))
            .ToList();
    }

    private async Task SyncEpgInBackgroundAsync(string epgUrl)
    {
        if (_epgService is null)
        {
            return;
        }

        try
        {
            var imported = await _epgService.SyncFromUrlsAsync(epgUrl).ConfigureAwait(false);
            if (imported > 0)
            {
                _eventPublisher?.Publish(new DataChangedMessage(nameof(SyncEpgInBackgroundAsync), DateTimeOffset.UtcNow));
            }
        }
        catch
        {
            // Non-fatal: EPG sync runs best-effort in background.
        }
    }

    private static IReadOnlyList<StreamLineDto> ParseLines(Channel channel)
    {
        if (string.IsNullOrWhiteSpace(channel.BackupStreamsRaw))
        {
            return [new StreamLineDto("线路 1", channel.StreamUrl, channel.LatencyMs, $"{channel.Resolution} {channel.Fps}fps")];
        }

        var lines = new List<StreamLineDto>();
        var segments = channel.BackupStreamsRaw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var segment in segments)
        {
            var parts = segment.Split('|');
            if (parts.Length < 2)
            {
                continue;
            }

            var name = parts[0].Trim();
            var url = parts[1].Trim();
            var latency = parts.Length >= 3 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLatency)
                ? parsedLatency
                : channel.LatencyMs;
            var quality = parts.Length >= 4 && !string.IsNullOrWhiteSpace(parts[3])
                ? parts[3].Trim()
                : $"{channel.Resolution} {channel.Fps}fps";

            lines.Add(new StreamLineDto(name, url, latency, quality));
        }

        if (lines.Count == 0)
        {
            lines.Add(new StreamLineDto("线路 1", channel.StreamUrl, channel.LatencyMs, $"{channel.Resolution} {channel.Fps}fps"));
        }

        return lines;
    }

    private static string BuildShortCode(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length <= 2)
        {
            return trimmed.ToUpperInvariant();
        }

        return trimmed[..2].ToUpperInvariant();
    }

    private static (string Key, string Name) ResolveGroup(string? rawGroupTitle, string channelName)
    {
        var trimmedGroup = rawGroupTitle?.Trim() ?? string.Empty;
        var isGenericGroup =
            string.IsNullOrWhiteSpace(trimmedGroup) ||
            trimmedGroup.Equals("全部", StringComparison.OrdinalIgnoreCase) ||
            trimmedGroup.Equals("all", StringComparison.OrdinalIgnoreCase) ||
            trimmedGroup.Equals("未分组", StringComparison.OrdinalIgnoreCase) ||
            trimmedGroup.Equals("uncategorized", StringComparison.OrdinalIgnoreCase) ||
            trimmedGroup.Equals("default", StringComparison.OrdinalIgnoreCase) ||
            trimmedGroup.Equals("其他", StringComparison.OrdinalIgnoreCase) ||
            trimmedGroup.Equals("other", StringComparison.OrdinalIgnoreCase) ||
            trimmedGroup.Equals("others", StringComparison.OrdinalIgnoreCase);

        if (!isGenericGroup)
        {
            var canonicalKey = MatchCanonicalGroupKey(trimmedGroup);
            return (canonicalKey ?? trimmedGroup.ToLowerInvariant(), trimmedGroup);
        }

        // Smart fallback: infer canonical category from channel name (multilingual keywords).
        var inferredKey = InferGroupKeyFromChannelName(channelName);
        var defaultName = inferredKey switch
        {
            "cctv" => "央视",
            "satellite" => "卫视",
            "sports" => "体育",
            "movies" => "影视",
            "news" => "新闻",
            "documentary" => "纪录片",
            "kids" => "少儿",
            "music" => "音乐",
            "uhd" => "4K HDR",
            _ => "其他",
        };

        return (inferredKey, defaultName);
    }

    private static string? MatchCanonicalGroupKey(string text)
    {
        if (ContainsAny(text, "央视", "中央", "cctv", "cgtn"))
        {
            return "cctv";
        }

        if (ContainsAny(text, "卫视", "satellite"))
        {
            return "satellite";
        }

        if (ContainsAny(text, "体育", "sport", "espn", "nba", "fifa", "ufc", "足球", "篮球", "高尔夫"))
        {
            return "sports";
        }

        if (ContainsAny(text, "电影", "影视", "影院", "剧场", "movie", "cinema", "film", "hbo", "drama"))
        {
            return "movies";
        }

        if (ContainsAny(text, "新闻", "资讯", "news", "cnn", "bbc", "bloomberg", "cnbc"))
        {
            return "news";
        }

        if (ContainsAny(text, "纪录", "纪实", "探索", "地理", "documentary", "discovery", "nat geo", "national geographic", "history"))
        {
            return "documentary";
        }

        if (ContainsAny(text, "少儿", "卡通", "动漫", "动画", "儿童", "kids", "cartoon", "disney", "anime", "nick"))
        {
            return "kids";
        }

        if (ContainsAny(text, "音乐", "戏曲", "music", "mtv", "concert", "opera"))
        {
            return "music";
        }

        if (ContainsAny(text, "4k", "uhd", "hdr"))
        {
            return "uhd";
        }

        return null;
    }

    private static string InferGroupKeyFromChannelName(string channelName)
    {
        if (string.IsNullOrWhiteSpace(channelName))
        {
            return "other";
        }

        // Check sports/movies/news/documentary/kids before generic 4K/CCTV if specific sub-genre matches,
        // while keeping CCTV-5 under sports and other CCTV channels under cctv.
        if (ContainsAny(channelName, "体育", "sport", "espn", "nba", "fifa", "ufc", "golf", "tennis", "f1", "足球", "篮球", "高尔夫", "cctv-5", "cctv5"))
        {
            return "sports";
        }

        if (ContainsAny(channelName, "cctv", "央视", "中央", "cgtn"))
        {
            return "cctv";
        }

        if (ContainsAny(channelName, "卫视"))
        {
            return "satellite";
        }

        if (ContainsAny(channelName, "电影", "影视", "影院", "剧场", "movie", "cinema", "film", "hbo", "amc", "star movies"))
        {
            return "movies";
        }

        if (ContainsAny(channelName, "新闻", "资讯", "news", "cnn", "bbc", "cnbc", "bloomberg", "nhk", "aljazeera", "凤凰"))
        {
            return "news";
        }

        if (ContainsAny(channelName, "纪录", "纪实", "探索", "地理", "discovery", "nat geo", "national geographic", "history", "animal planet", "docu"))
        {
            return "documentary";
        }

        if (ContainsAny(channelName, "少儿", "卡通", "动漫", "动画", "儿童", "kids", "cartoon", "disney", "nick", "baby", "anime"))
        {
            return "kids";
        }

        if (ContainsAny(channelName, "音乐", "戏曲", "music", "mtv", "concert", "opera"))
        {
            return "music";
        }

        if (ContainsAny(channelName, "4k", "uhd", "hdr"))
        {
            return "uhd";
        }

        return "other";
    }

    private static bool ContainsAny(string source, params string[] keywords)
    {
        foreach (var keyword in keywords)
        {
            if (source.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
