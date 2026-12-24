// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.WinUI;
using Microsoft.UI.Dispatching;

namespace Lumio.WinUI.Helpers;

public static class UIHelper
{
    private static DispatcherQueue? _uiDispatcherQueue;

    /// <summary>
    /// Captures the main UI thread <see cref="DispatcherQueue"/> once on startup
    /// so background threads can safely marshal work to the UI thread.
    /// </summary>
    public static void Initialize(DispatcherQueue dispatcherQueue)
    {
        ArgumentNullException.ThrowIfNull(dispatcherQueue);
        _uiDispatcherQueue = dispatcherQueue;
    }

    private static DispatcherQueue ResolveDispatcherQueue()
    {
        return _uiDispatcherQueue
            ?? App.MainWindow?.DispatcherQueue
            ?? DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException("No UI DispatcherQueue is available. Ensure UIHelper.Initialize(...) is called on the UI thread.");
    }

    public static Task ExecuteOnUIThreadAsync(
        Action callback,
        DispatcherQueuePriority priority = DispatcherQueuePriority.Normal)
    {
        ArgumentNullException.ThrowIfNull(callback);

        var dispatcherQueue = ResolveDispatcherQueue();
        if (dispatcherQueue.HasThreadAccess && priority == DispatcherQueuePriority.Normal)
        {
            callback();
            return Task.CompletedTask;
        }

        return dispatcherQueue.EnqueueAsync(callback, priority);
    }

    public static Task<T> ExecuteOnUIThreadAsync<T>(
        Func<Task<T>> callback,
        DispatcherQueuePriority priority = DispatcherQueuePriority.Normal)
    {
        ArgumentNullException.ThrowIfNull(callback);

        var dispatcherQueue = ResolveDispatcherQueue();
        if (dispatcherQueue.HasThreadAccess && priority == DispatcherQueuePriority.Normal)
        {
            return callback();
        }

        return dispatcherQueue.EnqueueAsync(callback, priority);
    }
}
