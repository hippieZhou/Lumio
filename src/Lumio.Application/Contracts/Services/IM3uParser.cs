// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Application.Models;

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Parsed M3U playlist including extracted channel entries and optional header EPG URL (<c>url-tvg</c> / <c>x-tvg-url</c>).
/// </summary>
public sealed record ParsedM3uPlaylist(
    IReadOnlyList<ParsedM3uChannel> Channels,
    string? EpgUrl);

/// <summary>
/// Parses M3U / M3U8 IPTV playlist content into structured channel entries and playlist metadata.
/// </summary>
public interface IM3uParser
{
    IReadOnlyList<ParsedM3uChannel> Parse(string content);

    ParsedM3uPlaylist ParseWithMetadata(string content);
}
