// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services.Settings;

public enum StartupState
{
    Disabled,
    Enabled,
    DisabledByUser,
    DisabledByPolicy,
}

public interface IStartupSettings
{
    public Task<StartupState> GetStateAsync();
    public Task<bool> IsEnabledAsync();
    public Task<bool> SetEnabledAsync(bool enable);
}

