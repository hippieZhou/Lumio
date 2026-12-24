// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Helpers;

namespace Lumio.WinUI.Services;

public sealed class DialogService : IDialogService
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private static XamlRoot GetCurrentXamlRoot()
    {
        return App.MainWindow?.Content?.XamlRoot
            ?? throw new InvalidOperationException("No active XamlRoot available to display the dialog.");
    }

    public Task<ContentDialogResult> ShowAlertAsync(string title, string message, string closeButtonText = "")
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
            },
            CloseButtonText = string.IsNullOrWhiteSpace(closeButtonText) ? "Common_Ok".GetLocalized() : closeButtonText,
            DefaultButton = ContentDialogButton.Close,
            Style = App.Current.Resources["DefaultContentDialogStyle"] as Style,
        };

        return ShowDialogAsync(dialog);
    }

    public async Task<bool> ShowConfirmAsync(
        string title,
        string message,
        string primaryButtonText = "",
        string cancelButtonText = "")
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = string.IsNullOrWhiteSpace(primaryButtonText) ? "Common_Ok".GetLocalized() : primaryButtonText,
            CloseButtonText = string.IsNullOrWhiteSpace(cancelButtonText) ? "Common_Cancel".GetLocalized() : cancelButtonText,
            DefaultButton = ContentDialogButton.Primary,
            Style = App.Current.Resources["DefaultContentDialogStyle"] as Style,
        };

        var result = await ShowDialogAsync(dialog);
        return result == ContentDialogResult.Primary;
    }

    public async Task<string?> ShowPromptAsync(
        string title,
        string message,
        string defaultText = "",
        string primaryButtonText = "",
        string cancelButtonText = "")
    {
        var textBox = new TextBox
        {
            Text = defaultText,
            Margin = new Thickness(0, 12, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var panel = new StackPanel
        {
            Spacing = 8,
        };

        if (!string.IsNullOrWhiteSpace(message))
        {
            panel.Children.Add(new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        panel.Children.Add(textBox);

        var dialog = new ContentDialog
        {
            Title = title,
            Content = panel,
            PrimaryButtonText = string.IsNullOrWhiteSpace(primaryButtonText) ? "Common_Ok".GetLocalized() : primaryButtonText,
            CloseButtonText = string.IsNullOrWhiteSpace(cancelButtonText) ? "Common_Cancel".GetLocalized() : cancelButtonText,
            DefaultButton = ContentDialogButton.Primary,
            Style = App.Current.Resources["DefaultContentDialogStyle"] as Style,
        };

        var result = await ShowDialogAsync(dialog);
        return result == ContentDialogResult.Primary ? textBox.Text : null;
    }

    public async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        await _semaphore.WaitAsync();
        try
        {
            return await UIHelper.ExecuteOnUIThreadAsync(async () =>
            {
                FrameworkElement? rootElement = null;
                TypedEventHandler<FrameworkElement, object>? themeChangedHandler = null;

                try
                {
                    dialog.XamlRoot ??= GetCurrentXamlRoot();

                    rootElement = (dialog.XamlRoot?.Content as FrameworkElement)
                        ?? (App.MainWindow?.Content as FrameworkElement);

                    if (dialog.RequestedTheme == ElementTheme.Default && rootElement is not null)
                    {
                        dialog.RequestedTheme = rootElement.ActualTheme;
                        themeChangedHandler = (sender, _) => dialog.RequestedTheme = sender.ActualTheme;
                        rootElement.ActualThemeChanged += themeChangedHandler;
                    }

                    return await dialog.ShowAsync();
                }
                finally
                {
                    if (rootElement is not null && themeChangedHandler is not null)
                    {
                        rootElement.ActualThemeChanged -= themeChangedHandler;
                    }
                }
            });
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
