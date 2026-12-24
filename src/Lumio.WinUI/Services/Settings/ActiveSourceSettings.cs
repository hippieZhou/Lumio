// Copyright (c) hippieZhou. All rights reserved.

using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Settings;

namespace Lumio.WinUI.Services.Settings;

/// <summary>
/// Persists the user's currently selected IPTV subscription source ID.
/// </summary>
public sealed class ActiveSourceSettings : SettingServiceBase<Guid?>, IActiveSourceSettings
{
    public const string ActiveSourceSettingsKey = "ActiveSubscriptionSourceId";

    public ActiveSourceSettings(ILocalSettingsService localSettingsService)
        : base(localSettingsService)
    {
    }

    protected override string SettingsKey => ActiveSourceSettingsKey;

    protected override Guid? DefaultValue => null;

    public Guid? ActiveSourceId => Value;

    public Task SetActiveSourceIdAsync(Guid? sourceId) => SetValueAsync(sourceId);
}
