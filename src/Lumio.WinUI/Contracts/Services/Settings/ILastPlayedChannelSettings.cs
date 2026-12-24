// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services.Settings;

/// <summary>
/// Persists the last played channel ID so the app can resume playback on next launch.
/// </summary>
public interface ILastPlayedChannelSettings
{
    Guid? LastChannelId { get; }

    Task InitializeAsync();

    void TrackCurrentChannel(Guid? channelId);

    Task SetLastChannelIdAsync(Guid? channelId);

    Task FlushAsync();
}
