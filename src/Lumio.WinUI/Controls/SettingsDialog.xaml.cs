// Copyright (c) hippieZhou. All rights reserved.

using System.Globalization;
using CommunityToolkit.Common;
using CommunityToolkit.WinUI;
using Lumio.WinUI.Models;
using Lumio.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Lumio.WinUI.Controls;

public sealed partial class SettingsDialog : ContentDialog
{
    public SettingsViewModel ViewModel { get; }

    public SettingsDialog()
    {
        ViewModel = App.GetService<SettingsViewModel>();
        InitializeComponent();
        Closed += OnDialogClosed;
    }

    private void OnDialogClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Closed -= OnDialogClosed;
        ViewModel.Uninitialize();
    }

    public static Visibility ToVisibility(bool value)
        => value ? Visibility.Visible : Visibility.Collapsed;

    public static string FormatTotalLogSize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                "Settings_Logs_TotalSize".GetLocalized(),
                Converters.ToFileSizeString(0));
        }

        var bytes = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Sum(file => new FileInfo(file).Length);

        return string.Format(
            CultureInfo.CurrentCulture,
            "Settings_Logs_TotalSize".GetLocalized(),
            Converters.ToFileSizeString(bytes));
    }

    private async void OnImportLocalM3uClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            ViewMode = PickerViewMode.List,
        };
        picker.FileTypeFilter.Add(".m3u");
        picker.FileTypeFilter.Add(".m3u8");
        picker.FileTypeFilter.Add(".txt");

        if (App.MainWindow is not null)
        {
            var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
            InitializeWithWindow.Initialize(picker, hwnd);
        }

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            await ViewModel.ImportLocalFileAsync(file.Path);
        }
    }

    private async void OnSyncSingleSourceClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SubscriptionSourceItem source })
        {
            await ViewModel.SyncSourceCommand.ExecuteAsync(source);
        }
    }

    private async void OnDeleteSourceClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SubscriptionSourceItem source })
        {
            await ViewModel.DeleteSourceCommand.ExecuteAsync(source);
        }
    }
}
