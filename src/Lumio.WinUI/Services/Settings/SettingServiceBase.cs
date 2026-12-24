// Copyright (c) hippieZhou. All rights reserved.

using Lumio.WinUI.Contracts.Services;

namespace Lumio.WinUI.Services.Settings;

/// <summary>
/// Generic base class for application settings with in-memory caching,
/// automatic persistence via <see cref="ILocalSettingsService"/>, and unified <see cref="ApplyAsync"/> lifecycle.
/// </summary>
public abstract class SettingServiceBase<T>
{
    private readonly ILocalSettingsService _localSettingsService;

    protected SettingServiceBase(ILocalSettingsService localSettingsService)
    {
        _localSettingsService = localSettingsService;
        Value = DefaultValue;
    }

    protected abstract string SettingsKey { get; }

    protected abstract T DefaultValue { get; }

    public T Value { get; protected set; }

    public virtual async Task InitializeAsync()
    {
        Value = await LoadFromSettingsAsync().ConfigureAwait(false);
    }

    public virtual async Task SetValueAsync(T value)
    {
        Value = value;
        await ApplyAsync().ConfigureAwait(false);
        await SaveToSettingsAsync(value).ConfigureAwait(false);
    }

    public virtual Task ApplyAsync() => Task.CompletedTask;

    protected virtual async Task<T> LoadFromSettingsAsync()
    {
        var saved = await _localSettingsService.ReadSettingAsync<T>(SettingsKey).ConfigureAwait(false);
        return saved is not null ? saved : DefaultValue;
    }

    protected virtual Task SaveToSettingsAsync(T value)
    {
        return _localSettingsService.SaveSettingAsync(SettingsKey, value);
    }
}
