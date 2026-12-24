// Copyright (c) hippieZhou. All rights reserved.

using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Settings;

namespace Lumio.WinUI.Services.Settings;

/// <summary>
/// Persists the user's playback volume (0–100).
/// </summary>
public sealed class PlaybackVolumeSettings : SettingServiceBase<double>, IPlaybackVolumeSettings
{
    public const string PlaybackVolumeSettingsKey = "PlaybackVolume";

    public PlaybackVolumeSettings(ILocalSettingsService localSettingsService)
        : base(localSettingsService)
    {
    }

    protected override string SettingsKey => PlaybackVolumeSettingsKey;

    protected override double DefaultValue => 78.0;

    public double Volume => Value;

    public Task SetVolumeAsync(double volume) => SetValueAsync(Math.Clamp(volume, 0.0, 100.0));

    protected override async Task<double> LoadFromSettingsAsync()
    {
        var saved = await base.LoadFromSettingsAsync().ConfigureAwait(false);
        return Math.Clamp(saved, 0.0, 100.0);
    }
}
