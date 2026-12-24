// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Settings;
using Lumio.WinUI.Extensions;
using Lumio.WinUI.Helpers;

namespace Lumio.WinUI.Services.Settings;

/// <summary>
/// Manages application theme persistence and live synchronization.
/// When <see cref="ElementTheme.Default"/> is selected, resolves the real Windows system theme
/// via <see cref="UISettings"/> and listens for <see cref="UISettings.ColorValuesChanged"/>.
/// </summary>
public sealed class ThemeSettings : SettingServiceBase<ElementTheme>, IThemeSettings, IDisposable
{
    public const string ThemeSettingsKey = "AppTheme";

    private readonly UISettings _uiSettings = new();

    public ThemeSettings(ILocalSettingsService localSettingsService)
        : base(localSettingsService)
    {
        _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;
    }

    protected override string SettingsKey => ThemeSettingsKey;

    protected override ElementTheme DefaultValue => ElementTheme.Dark;

    public ElementTheme Theme => Value;

    public Task SetThemeAsync(ElementTheme theme) => SetValueAsync(theme);

    public Task SetRequestedThemeAsync() => ApplyAsync();

    public override Task ApplyAsync()
    {
        ApplyEffectiveTheme(ResolveEffectiveTheme(Value));
        return Task.CompletedTask;
    }

    private static void ApplyEffectiveTheme(ElementTheme effectiveTheme)
    {
        if (App.MainWindow is not { } window)
        {
            return;
        }

        if (window.Content is FrameworkElement rootElement)
        {
            rootElement.RequestedTheme = effectiveTheme;
        }

        window.ApplyThemeToCaptionButtons(effectiveTheme);
    }

    protected override async Task<ElementTheme> LoadFromSettingsAsync()
    {
        var themeName = await base.LoadFromSettingsAsync().ConfigureAwait(false);
        return Enum.IsDefined(themeName) ? themeName : ElementTheme.Default;
    }

    private ElementTheme ResolveEffectiveTheme(ElementTheme requested)
    {
        if (requested != ElementTheme.Default)
        {
            return requested;
        }

        var background = _uiSettings.GetColorValue(UIColorType.Background);
        // Dark system background has low luminance (typically #000000).
        var isDark = (5 * background.G + 2 * background.R + background.B) <= (8 * 128);
        return isDark ? ElementTheme.Dark : ElementTheme.Light;
    }

    private async void OnSystemColorValuesChanged(UISettings sender, object args)
    {
        if (Value != ElementTheme.Default)
        {
            return;
        }

        try
        {
            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                ApplyEffectiveTheme(ResolveEffectiveTheme(ElementTheme.Default));
            });
        }
        catch
        {
            // Window may already be closing.
        }
    }

    public void Dispose()
    {
        _uiSettings.ColorValuesChanged -= OnSystemColorValuesChanged;
    }
}
