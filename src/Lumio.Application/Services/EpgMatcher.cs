// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Application.Contracts.Services;
using Lumio.Domain.Entities;

namespace Lumio.Application.Services;

public sealed class EpgMatcher : IEpgMatcher
{
    public (string Title, double Progress) MatchCurrentProgram(
        Channel channel,
        IReadOnlyList<EpgProgram> programs,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(programs);

        EpgProgram? matched = null;

        if (!string.IsNullOrWhiteSpace(channel.TvgId))
        {
            matched = programs.FirstOrDefault(p =>
                string.Equals(p.ChannelTvgId, channel.TvgId, StringComparison.OrdinalIgnoreCase) &&
                p.StartTime <= now &&
                p.EndTime >= now);
        }

        matched ??= programs.FirstOrDefault(p =>
            (string.Equals(p.ChannelName, channel.Name, StringComparison.OrdinalIgnoreCase) ||
             (!string.IsNullOrWhiteSpace(channel.TvgName) &&
              string.Equals(p.ChannelName, channel.TvgName, StringComparison.OrdinalIgnoreCase))) &&
            p.StartTime <= now &&
            p.EndTime >= now);

        matched ??= programs.FirstOrDefault(p =>
            !string.IsNullOrWhiteSpace(channel.TvgId) &&
            string.Equals(p.ChannelTvgId, channel.TvgId, StringComparison.OrdinalIgnoreCase));

        if (matched is null)
        {
            return ("精彩节目直播中", 0.42);
        }

        return (matched.Title, matched.CalculateProgress(now));
    }
}
