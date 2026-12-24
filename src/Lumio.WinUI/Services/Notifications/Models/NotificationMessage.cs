// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml;

namespace Lumio.WinUI.Services.Notifications.Models;

public sealed record NotificationMessage
{
    public string Title { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public NotificationSeverity Severity { get; init; } = NotificationSeverity.Informational;

    public TimeSpan? Duration { get; init; }

    public string? ActionText { get; init; }

    public Action? Action { get; init; }

    public Visibility ActionButtonVisibility =>
        !string.IsNullOrWhiteSpace(ActionText) && Action is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
}
