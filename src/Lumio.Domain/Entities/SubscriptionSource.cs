// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Domain.Entities;

/// <summary>
/// Represents a persisted IPTV M3U/M3U8 subscription source (remote URL or database-stored local M3U content).
/// </summary>
public sealed class SubscriptionSource : EntityBase
{
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Remote HTTP(S) subscription URL. Empty for local M3U imports so physical file paths are never stored.
    /// </summary>
    public string SourceUri { get; set; } = string.Empty;

    /// <summary>
    /// Persisted raw M3U/M3U8 content stored in SQLite for offline re-syncing without relying on local paths.
    /// </summary>
    public string? RawContent { get; set; }

    public bool IsLocalFile { get; set; }

    public bool IsBuiltIn { get; set; }

    public int ChannelCount { get; set; }

    public DateTimeOffset? LastSyncedAt { get; set; }

    public int SortOrder { get; set; }
}
