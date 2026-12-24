// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services;

public interface ILocalSettingsService
{
    public Task<T?> ReadSettingAsync<T>(string key);

    public Task SaveSettingAsync<T>(string key, T value);
}
