// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Entities;

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Matches channels to their active Electronic Program Guide (EPG) program and calculates progress.
/// </summary>
public interface IEpgMatcher
{
    (string Title, double Progress) MatchCurrentProgram(
        Channel channel,
        IReadOnlyList<EpgProgram> programs,
        DateTimeOffset now);
}
