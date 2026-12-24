// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.WinUI;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.ViewModels;
using Lumio.WinUI.Controls;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Microsoft.UI.Xaml;

namespace Lumio.WinUI.ViewModels.ControlViewModels;

/// <summary>
/// Manages Active Theater window chrome state: drawer open/close, fullscreen,
/// CompactOverlay (PiP), and opening the settings dialog.
/// </summary>
public sealed partial class TheaterChromeViewModel : ViewModelBase
{
    private readonly IWindowService? _windowService;
    private readonly IDialogService? _dialogService;

    public TheaterChromeViewModel(
        IWindowService windowService,
        IDialogService dialogService)
    {
        _windowService = windowService;
        _dialogService = dialogService;

        _windowService.WindowStateChanged += OnWindowStateChanged;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawerVisibility))]
    [NotifyPropertyChangedFor(nameof(DrawerToggleGlyph))]
    public partial bool IsDrawerOpen { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullScreenGlyph))]
    [NotifyPropertyChangedFor(nameof(FullScreenToolTip))]
    public partial bool IsFullScreen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawerVisibility))]
    [NotifyPropertyChangedFor(nameof(FullControlsVisibility))]
    [NotifyPropertyChangedFor(nameof(CompactPipBadgeVisibility))]
    [NotifyPropertyChangedFor(nameof(PipGlyph))]
    [NotifyPropertyChangedFor(nameof(PipToolTip))]
    public partial bool IsCompactOverlay { get; set; }

    public string DrawerToggleGlyph => IsDrawerOpen ? "\uE89F" : "\uE8A0";

    public string PipGlyph => IsCompactOverlay ? "\uE944" : "\uE8A7";

    public string PipToolTip => IsCompactOverlay
        ? "Capsule_ExitPipToolTip".GetLocalized()
        : "Capsule_PipToolTip".GetLocalized();

    public string FullScreenGlyph => IsFullScreen ? "\uE73F" : "\uE740";

    public string FullScreenToolTip => IsFullScreen
        ? "Capsule_ExitFullScreenToolTip".GetLocalized()
        : "Capsule_FullScreenToolTip".GetLocalized();

    public Visibility DrawerVisibility => IsDrawerOpen && !IsCompactOverlay ? Visibility.Visible : Visibility.Collapsed;

    public Visibility FullControlsVisibility => IsCompactOverlay ? Visibility.Collapsed : Visibility.Visible;

    public Visibility CompactPipBadgeVisibility => IsCompactOverlay ? Visibility.Visible : Visibility.Collapsed;

    public void SyncWindowState(WindowStateSnapshot snapshot)
    {
        IsFullScreen = snapshot.IsFullScreen;
        IsCompactOverlay = snapshot.IsCompactOverlay;
    }

    public void Detach()
    {
        if (_windowService is not null)
        {
            _windowService.WindowStateChanged -= OnWindowStateChanged;
        }
    }

    [RelayCommand]
    private void ToggleDrawer()
    {
        if (IsCompactOverlay)
        {
            return;
        }

        IsDrawerOpen = !IsDrawerOpen;
    }

    [RelayCommand]
    private void ToggleFullScreen()
    {
        if (_windowService is not null)
        {
            _windowService.ToggleFullScreen();
        }
        else
        {
            IsFullScreen = !IsFullScreen;
        }
    }

    [RelayCommand]
    private void ToggleCompactOverlay(double rasterizationScale)
    {
        var scale = rasterizationScale > 0 ? rasterizationScale : 1.0;
        if (_windowService is not null)
        {
            _windowService.ToggleCompactOverlay(scale);
        }
        else
        {
            IsCompactOverlay = !IsCompactOverlay;
        }
    }

    [RelayCommand]
    private async Task ToggleSettingsAsync()
    {
        if (_dialogService is null)
        {
            return;
        }

        var dialog = App.GetService<SettingsDialog>();
        await _dialogService.ShowDialogAsync(dialog);
    }

    private void OnWindowStateChanged(object? sender, WindowStateSnapshot snapshot)
    {
        _ = UIHelper.ExecuteOnUIThreadAsync(() => SyncWindowState(snapshot));
    }
}
