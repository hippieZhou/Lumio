// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Models;

/// <summary>
/// Represents a selectable stream source line for a channel.
/// </summary>
public sealed record StreamLineDto(
    string Name,
    string StreamUrl,
    int LatencyMs,
    string QualityLabel);

/// <summary>
/// Represents a parsed channel entry from an M3U playlist.
/// </summary>
public sealed record ParsedM3uChannel(
    string Name,
    string StreamUrl,
    string GroupTitle,
    string? TvgId,
    string? TvgName,
    string? LogoUrl);

/// <summary>
/// Snapshot of a channel combined with its matched live EPG program.
/// </summary>
public sealed record ChannelSnapshotDto(
    Guid Id,
    string Name,
    string ShortCode,
    string BadgeColorHex,
    string? LogoUrl,
    string GroupKey,
    string GroupName,
    string StreamUrl,
    IReadOnlyList<StreamLineDto> Lines,
    string Resolution,
    int Fps,
    int LatencyMs,
    bool IsFavorite,
    bool Is4KHdr,
    string CurrentProgramTitle,
    double CurrentProgramProgress);
