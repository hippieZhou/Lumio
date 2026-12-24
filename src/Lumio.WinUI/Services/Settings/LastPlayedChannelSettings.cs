// Copyright (c) hippieZhou. All rights reserved.

using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Settings;

namespace Lumio.WinUI.Services.Settings;

/// <summary>
/// Tracks and persists the last played channel ID across application sessions.
/// </summary>
public sealed class LastPlayedChannelSettings : SettingServiceBase<Guid?>, ILastPlayedChannelSettings
{
    public const string LastPlayedChannelSettingsKey = "LastPlayedChannelId";

    private Guid? _trackedChannelId;
    private bool _hasTrackedChannel;

    public LastPlayedChannelSettings(ILocalSettingsService localSettingsService)
        : base(localSettingsService)
    {
    }

    protected override string SettingsKey => LastPlayedChannelSettingsKey;

    protected override Guid? DefaultValue => null;

    public Guid? LastChannelId => Value;

    public void TrackCurrentChannel(Guid? channelId)
    {
        _trackedChannelId = channelId;
        _hasTrackedChannel = true;
    }

    public Task SetLastChannelIdAsync(Guid? channelId)
    {
        _trackedChannelId = channelId;
        _hasTrackedChannel = true;
        return SetValueAsync(channelId);
    }

    public Task FlushAsync()
    {
        if (!_hasTrackedChannel)
        {
            return Task.CompletedTask;
        }

        return SetValueAsync(_trackedChannelId);
    }
}
