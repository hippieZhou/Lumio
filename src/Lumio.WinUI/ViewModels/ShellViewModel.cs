// Copyright (c) hippieZhou. All rights reserved.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.WinUI;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Controls;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Lumio.WinUI.Services.Notifications.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Lumio.WinUI.ViewModels;

public partial class ShellViewModel : ObservableRecipient
{
    private readonly INavigationService _navigationService;
    private readonly IWindowService _windowService;
    private readonly IDialogService _dialogService;
    private readonly IMessenger _messenger;

    public ObservableCollection<NotificationMessage> ActiveNotifications { get; } = [];

    [ObservableProperty]
    public partial string TitleBarText { get; set; } = "Lumio";

    [ObservableProperty]
    public partial double ChromeOpacity { get; set; } = 1.0;

    [ObservableProperty]
    public partial bool IsBackEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinGlyph))]
    [NotifyPropertyChangedFor(nameof(PinToolTip))]
    public partial bool IsAlwaysOnTop { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleBarVisibility))]
    public partial bool IsFullScreen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullControlsVisibility))]
    [NotifyPropertyChangedFor(nameof(TitleBarVisibility))]
    public partial bool IsCompactOverlay { get; set; }

    public string PinGlyph => IsAlwaysOnTop ? "\uE77A" : "\uE718";

    public string PinToolTip => IsAlwaysOnTop
        ? "Shell_UnpinToolTip".GetLocalized()
        : "Shell_PinToolTip".GetLocalized();

    public Visibility FullControlsVisibility => IsCompactOverlay ? Visibility.Collapsed : Visibility.Visible;

    public Visibility TitleBarVisibility => IsFullScreen || IsCompactOverlay ? Visibility.Collapsed : Visibility.Visible;

    public ShellViewModel(
        INavigationService navigationService,
        IWindowService windowService,
        IDialogService dialogService,
        IMessenger messenger)
    {
        _navigationService = navigationService;
        _windowService = windowService;
        _dialogService = dialogService;
        _messenger = messenger;

        _navigationService.Navigated += OnNavigated;
        _windowService.WindowStateChanged += OnWindowStateChanged;
        _messenger.Register<ShellViewModel, NotificationMessage>(this, static (recipient, message) =>
        {
            _ = recipient.EnqueueNotificationAsync(message);
        });
        _messenger.Register<ShellViewModel, TheaterHeaderStatusMessage>(this, static (recipient, message) =>
        {
            _ = UIHelper.ExecuteOnUIThreadAsync(() => recipient.TitleBarText = message.TitleText);
        });
        _messenger.Register<ShellViewModel, TheaterChromeVisibilityMessage>(this, static (recipient, message) =>
        {
            _ = UIHelper.ExecuteOnUIThreadAsync(() => recipient.ChromeOpacity = message.IsVisible ? 1.0 : 0.0);
        });

        IsAlwaysOnTop = _windowService.IsAlwaysOnTop;
        IsFullScreen = _windowService.IsFullScreen;
        IsCompactOverlay = _windowService.IsCompactOverlay;
    }

    internal void Initialize(Frame navigationFrame)
    {
        _navigationService.Frame = navigationFrame;
    }

    internal void Uninitialize()
    {
        _navigationService.Navigated -= OnNavigated;
        _windowService.WindowStateChanged -= OnWindowStateChanged;
        _messenger.UnregisterAll(this);
    }

    public void DismissNotification(NotificationMessage message)
    {
        ActiveNotifications.Remove(message);
    }

    private async Task EnqueueNotificationAsync(NotificationMessage notification)
    {
        await UIHelper.ExecuteOnUIThreadAsync(() =>
        {
            ActiveNotifications.Insert(0, notification);
            while (ActiveNotifications.Count > 3)
            {
                ActiveNotifications.RemoveAt(ActiveNotifications.Count - 1);
            }
        });

        var duration = notification.Duration ?? TimeSpan.FromSeconds(3.5);
        await Task.Delay(duration).ConfigureAwait(false);

        await UIHelper.ExecuteOnUIThreadAsync(() =>
        {
            ActiveNotifications.Remove(notification);
        });
    }

    private void OnNavigated(object sender, NavigationEventArgs e)
    {
        IsBackEnabled = _navigationService.CanGoBack;
    }

    private void OnWindowStateChanged(object? sender, WindowStateSnapshot snapshot)
    {
        _ = UIHelper.ExecuteOnUIThreadAsync(() =>
        {
            IsAlwaysOnTop = snapshot.IsAlwaysOnTop;
            IsFullScreen = snapshot.IsFullScreen;
            IsCompactOverlay = snapshot.IsCompactOverlay;
        });
    }

    [RelayCommand]
    private void Back()
    {
        _navigationService.GoBack();
    }

    [RelayCommand]
    private async Task OpenSettingsAsync()
    {
        var dialog = App.GetService<SettingsDialog>();
        await _dialogService.ShowDialogAsync(dialog);
    }

    [RelayCommand]
    private void ToggleAlwaysOnTop()
    {
        if (App.MainWindow is { } mainWindow)
        {
            _windowService.Attach(mainWindow);
        }

        _windowService.ToggleAlwaysOnTop();
    }
}
