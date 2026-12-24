// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Application.Models;

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Manages channel playlists, M3U imports, favorites, and EPG-enriched channel queries.
/// </summary>
public interface IPlaylistService
{
    Task<IReadOnlyList<ChannelSnapshotDto>> GetChannelsAsync(
        Guid? subscriptionSourceId = null,
        CancellationToken cancellationToken = default);

    Task<int> ImportM3uAsync(
        string m3uContent,
        Guid? subscriptionSourceId = null,
        CancellationToken cancellationToken = default);

    Task ToggleFavoriteAsync(Guid channelId, CancellationToken cancellationToken = default);

    Task RecordPlaybackAsync(Guid channelId, string channelName, string lineName, int durationSeconds, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetRecentChannelIdsAsync(int limit = 30, CancellationToken cancellationToken = default);
}
