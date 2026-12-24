// Copyright (c) hippieZhou. All rights reserved.

using System.Text.RegularExpressions;
using Lumio.Application.Contracts.Services;
using Lumio.Application.Models;

namespace Lumio.Infrastructure.Parsing;

/// <summary>
/// Parses standard IPTV #EXTM3U / #EXTINF playlists with url-tvg, x-tvg-url, tvg-id, tvg-name, tvg-logo, and group-title attributes.
/// </summary>
public sealed partial class M3uParser : IM3uParser
{
    [GeneratedRegex(@"([a-zA-Z0-9\-]+)=""([^""]*)""", RegexOptions.Compiled)]
    private static partial Regex AttributeRegex();

    public IReadOnlyList<ParsedM3uChannel> Parse(string content)
        => ParseWithMetadata(content).Channels;

    public ParsedM3uPlaylist ParseWithMetadata(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return new ParsedM3uPlaylist([], null);
        }

        var results = new List<ParsedM3uChannel>();
        var lines = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        string? epgUrl = null;
        string? pendingName = null;
        string? pendingGroup = null;
        string? pendingTvgId = null;
        string? pendingTvgName = null;
        string? pendingLogo = null;

        foreach (var line in lines)
        {
            if (line.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase))
            {
                foreach (Match match in AttributeRegex().Matches(line))
                {
                    var key = match.Groups[1].Value;
                    var value = match.Groups[2].Value.Trim();
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        continue;
                    }

                    if (key.Equals("url-tvg", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("x-tvg-url", StringComparison.OrdinalIgnoreCase))
                    {
                        epgUrl = value;
                    }
                }

                continue;
            }

            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                var commaIndex = line.LastIndexOf(',');
                pendingName = commaIndex >= 0 && commaIndex < line.Length - 1
                    ? line[(commaIndex + 1)..].Trim()
                    : "未命名频道";

                var headerSegment = commaIndex >= 0 ? line[..commaIndex] : line;
                pendingGroup = null;
                pendingTvgId = null;
                pendingTvgName = null;
                pendingLogo = null;

                foreach (Match match in AttributeRegex().Matches(headerSegment))
                {
                    var key = match.Groups[1].Value;
                    var value = match.Groups[2].Value;

                    if (key.Equals("group-title", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingGroup = value;
                    }
                    else if (key.Equals("tvg-id", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingTvgId = value;
                    }
                    else if (key.Equals("tvg-name", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingTvgName = value;
                    }
                    else if (key.Equals("tvg-logo", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingLogo = value;
                    }
                }

                continue;
            }

            if (line.StartsWith('#'))
            {
                continue;
            }

            if (pendingName is not null)
            {
                results.Add(new ParsedM3uChannel(
                    pendingName,
                    line,
                    string.IsNullOrWhiteSpace(pendingGroup) ? "全部" : pendingGroup,
                    pendingTvgId,
                    pendingTvgName,
                    pendingLogo));

                pendingName = null;
                pendingGroup = null;
                pendingTvgId = null;
                pendingTvgName = null;
                pendingLogo = null;
            }
        }

        return new ParsedM3uPlaylist(results, epgUrl);
    }
}
