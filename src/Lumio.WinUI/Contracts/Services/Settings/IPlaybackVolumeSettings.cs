// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services.Settings;

public interface IPlaybackVolumeSettings
{
    double Volume { get; }

    Task InitializeAsync();

    Task SetVolumeAsync(double volume);
}
