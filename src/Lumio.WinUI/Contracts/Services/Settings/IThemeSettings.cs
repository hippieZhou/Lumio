// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml;

namespace Lumio.WinUI.Contracts.Services.Settings;

public interface IThemeSettings
{
    public ElementTheme Theme
    {
        get;
    }

    public Task InitializeAsync();

    public Task SetThemeAsync(ElementTheme theme);

    public Task SetRequestedThemeAsync();
}
