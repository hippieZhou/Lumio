// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.WinUI;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System.Diagnostics;
using Windows.UI;
using TitleBar = Microsoft.UI.Xaml.Controls.TitleBar;

namespace Lumio.WinUI.Extensions;

public static class WindowsExtensions
{
    public static void SetCustomTitleBar(this Window window, TitleBar titleBar)
    {
        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(titleBar);
        window.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets/WindowIcon.ico"));
        window.AppWindow.SetTaskbarIcon(Path.Combine(AppContext.BaseDirectory, "Assets/WindowIcon.ico"));

        window.Title = "AppDisplayName".GetLocalized() ?? Windows.ApplicationModel.Package.Current.DisplayName;
    }

    /// <summary>
    /// Synchronizes the Win32 caption buttons (minimize, maximize, close) with the active app theme
    /// when <see cref="Window.ExtendsContentIntoTitleBar"/> is enabled.
    /// </summary>
    public static void ApplyThemeToCaptionButtons(this Window window, ElementTheme effectiveTheme)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var titleBar = window.AppWindow.TitleBar;
        var isDark = effectiveTheme == ElementTheme.Dark;

        titleBar.PreferredTheme = isDark ? TitleBarTheme.Dark : TitleBarTheme.Light;

        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

        titleBar.ButtonForegroundColor = isDark ? Colors.White : Colors.Black;
        titleBar.ButtonHoverForegroundColor = isDark ? Colors.White : Colors.Black;
        titleBar.ButtonPressedForegroundColor = isDark
            ? Color.FromArgb(0xC0, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0xA0, 0x00, 0x00, 0x00);
        titleBar.ButtonInactiveForegroundColor = isDark
            ? Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x66, 0x00, 0x00, 0x00);

        titleBar.ButtonHoverBackgroundColor = isDark
            ? Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x12, 0x00, 0x00, 0x00);
        titleBar.ButtonPressedBackgroundColor = isDark
            ? Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x0B, 0x00, 0x00, 0x00);
    }
}
