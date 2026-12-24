// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Domain.Entities;

/// <summary>
/// Represents an Electronic Program Guide (EPG) schedule slot for a channel.
/// </summary>
public sealed class EpgProgram : EntityBase
{
    public string ChannelTvgId { get; set; } = string.Empty;

    public string ChannelName { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTimeOffset StartTime { get; set; }

    public DateTimeOffset EndTime { get; set; }

    public double CalculateProgress(DateTimeOffset now)
    {
        var total = (EndTime - StartTime).TotalSeconds;
        if (total <= 0)
        {
            return 0;
        }

        var elapsed = (now - StartTime).TotalSeconds;
        return Math.Clamp(elapsed / total, 0.0, 1.0);
    }
}
