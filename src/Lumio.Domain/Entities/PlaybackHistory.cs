// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Domain.Entities;

/// <summary>
/// Records a user's channel playback session for quick resume and analytics.
/// </summary>
public sealed class PlaybackHistory : EntityBase
{
    public Guid ChannelId { get; set; }

    public string ChannelName { get; set; } = string.Empty;

    public string LineName { get; set; } = "线路 1";

    public DateTimeOffset WatchedAt { get; set; }

    public int DurationSeconds { get; set; }
}
