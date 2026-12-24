// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Domain.Entities;

/// <summary>
/// Represents a live IPTV / streaming channel entry.
/// </summary>
public sealed class Channel : EntityBase
{
    public string Name { get; set; } = string.Empty;

    public string ShortCode { get; set; } = string.Empty;

    public string BadgeColorHex { get; set; } = "#2563EB";

    public string? LogoUrl { get; set; }

    public string StreamUrl { get; set; } = string.Empty;

    /// <summary>
    /// Optional backup stream URLs serialized as pipe-delimited entries (Name|Url|LatencyMs|Quality).
    /// </summary>
    public string? BackupStreamsRaw { get; set; }

    public string? TvgId { get; set; }

    public string? TvgName { get; set; }

    public string Resolution { get; set; } = "1080P";

    public int Fps { get; set; } = 60;

    public int LatencyMs { get; set; } = 24;

    public bool IsFavorite { get; set; }

    public bool Is4KHdr { get; set; }

    public int SortOrder { get; set; }

    public Guid GroupId { get; set; }

    public ChannelGroup? Group { get; set; }

    public Guid? SubscriptionSourceId { get; set; }

    public SubscriptionSource? SubscriptionSource { get; set; }
}
