// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Options;

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Manages LibVLC playback enhancement configuration, engine-restart tracking, and safe hot-reload lifecycle.
/// </summary>
public interface IPlaybackEngineService
{
    PlaybackEnhancementOptions CurrentOptions { get; }

    bool RequiresEngineRestart { get; }

    event EventHandler<bool>? RequiresEngineRestartChanged;

    Task InitializeOptionsAsync(CancellationToken cancellationToken = default);

    Task UpdateOptionsAsync(PlaybackEnhancementOptions options, CancellationToken cancellationToken = default);

    Task ReloadEngineAsync(CancellationToken cancellationToken = default);
}
