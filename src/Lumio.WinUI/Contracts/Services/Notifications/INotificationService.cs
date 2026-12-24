// Copyright (c) hippieZhou. All rights reserved.

using Lumio.WinUI.Services.Notifications.Models;

namespace Lumio.WinUI.Contracts.Services.Notifications;

public interface INotificationService
{
    public void Show(
        string title,
        string message,
        NotificationSeverity severity = NotificationSeverity.Informational,
        TimeSpan? duration = null,
        string? actionText = null,
        Action? action = null);

    public void Info(
        string title,
        string message,
        TimeSpan? duration = null,
        string? actionText = null,
        Action? action = null);

    public void Success(
        string title,
        string message,
        TimeSpan? duration = null);

    public void Warning(
        string title,
        string message,
        TimeSpan? duration = null);

    public void Error(
        string title,
        string message,
        TimeSpan? duration = null,
        string? actionText = null,
        Action? action = null);
}
