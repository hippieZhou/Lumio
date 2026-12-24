// Copyright (c) hippieZhou. All rights reserved.

using Lumio.WinUI.Extensions;
using Lumio.WinUI.Services.Notifications.Models;
using Lumio.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lumio.WinUI.Views;

public sealed partial class ShellPage : Page
{
    public ShellViewModel ViewModel { get; }

    public ShellPage(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        App.MainWindow.SetCustomTitleBar(AppTitleBar);
        Unloaded += OnUnloaded;

        ViewModel.Initialize(NavigationFrame);
    }

    public static InfoBarSeverity ToInfoBarSeverity(NotificationSeverity severity) => severity switch
    {
        NotificationSeverity.Success => InfoBarSeverity.Success,
        NotificationSeverity.Warning => InfoBarSeverity.Warning,
        NotificationSeverity.Error => InfoBarSeverity.Error,
        _ => InfoBarSeverity.Informational,
    };

    private void OnNotificationClosed(InfoBar sender, object args)
    {
        if (sender.Tag is NotificationMessage message)
        {
            ViewModel.DismissNotification(message);
        }
    }

    private void OnNotificationActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: NotificationMessage message })
        {
            ViewModel.DismissNotification(message);
            message.Action?.Invoke();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        Unloaded -= OnUnloaded;
        ViewModel.Uninitialize();
    }
}
