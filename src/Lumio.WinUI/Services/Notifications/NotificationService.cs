// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.Mvvm.Messaging;
using Lumio.WinUI.Contracts.Services.Notifications;
using Lumio.WinUI.Services.Notifications.Models;

namespace Lumio.WinUI.Services.Notifications;

public sealed class NotificationService : INotificationService
{
    private readonly IMessenger _messenger;

    public NotificationService(IMessenger messenger)
    {
        _messenger = messenger;
    }

    public void Show(
        string title,
        string message,
        NotificationSeverity severity = NotificationSeverity.Informational,
        TimeSpan? duration = null,
        string? actionText = null,
        Action? action = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);

        var notification = new NotificationMessage
        {
            Title = title,
            Message = message,
            Severity = severity,
            Duration = duration,
            ActionText = actionText,
            Action = action,
        };

        _messenger.Send(notification);
    }

    public void Info(
        string title,
        string message,
        TimeSpan? duration = null,
        string? actionText = null,
        Action? action = null)
        => Show(title, message, NotificationSeverity.Informational, duration, actionText, action);

    public void Success(
        string title,
        string message,
        TimeSpan? duration = null)
        => Show(title, message, NotificationSeverity.Success, duration);

    public void Warning(
        string title,
        string message,
        TimeSpan? duration = null)
        => Show(title, message, NotificationSeverity.Warning, duration);

    public void Error(
        string title,
        string message,
        TimeSpan? duration = null,
        string? actionText = null,
        Action? action = null)
        => Show(title, message, NotificationSeverity.Error, duration, actionText, action);
}
