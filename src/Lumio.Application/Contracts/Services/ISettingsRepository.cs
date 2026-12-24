// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Options;

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Persists and loads strongly-typed playback enhancement settings.
/// </summary>
public interface ISettingsRepository
{
    Task<PlaybackEnhancementOptions> LoadPlaybackEnhancementAsync(CancellationToken cancellationToken = default);

    Task SavePlaybackEnhancementAsync(PlaybackEnhancementOptions options, CancellationToken cancellationToken = default);
}
