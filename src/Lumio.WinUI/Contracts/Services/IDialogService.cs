// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml.Controls;

namespace Lumio.WinUI.Contracts.Services;

public interface IDialogService
{
    /// <summary>
    /// Displays a simple message/alert dialog with a close button.
    /// </summary>
    public Task<ContentDialogResult> ShowAlertAsync(string title, string message, string closeButtonText = "");

    /// <summary>
    /// Displays a confirmation dialog with primary and cancel buttons.
    /// </summary>
    public Task<bool> ShowConfirmAsync(string title, string message, string primaryButtonText = "", string cancelButtonText = "");

    /// <summary>
    /// Displays a prompt dialog with an input text box.
    /// </summary>
    public Task<string?> ShowPromptAsync(string title, string message, string defaultText = "", string primaryButtonText = "", string cancelButtonText = "");

    /// <summary>
    /// Displays a custom <see cref="ContentDialog"/>, automatically assigning its XamlRoot.
    /// </summary>
    public Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog);
}
