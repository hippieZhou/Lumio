// Copyright (c) hippieZhou. All rights reserved.

using Lumio.WinUI.Contracts.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Lumio.WinUI.Services;

/// <summary>
/// Manages WinUIEx window presenter transitions: Always-On-Top pinning, FullScreen, and CompactOverlay (PiP).
/// </summary>
public sealed class WindowService : IWindowService
{
    private Window? _window;
    private double _savedMinWidth = 960;
    private double _savedMinHeight = 620;
    private bool _hasSavedMinSize;
    private bool _isAlwaysOnTop;

    public bool IsAlwaysOnTop => _isAlwaysOnTop;

    public bool IsFullScreen => _window?.AppWindow?.Presenter.Kind == AppWindowPresenterKind.FullScreen;

    public bool IsCompactOverlay => _window?.AppWindow?.Presenter.Kind == AppWindowPresenterKind.CompactOverlay;

    public event EventHandler<WindowStateSnapshot>? WindowStateChanged;

    public void Attach(Window window)
    {
        if (ReferenceEquals(_window, window))
        {
            return;
        }

        if (_window?.AppWindow is { } previousAppWindow)
        {
            previousAppWindow.Changed -= OnAppWindowChanged;
        }

        _window = window;
        _window.AppWindow.Changed += OnAppWindowChanged;
        NotifyStateChanged();
    }

    public void SetAlwaysOnTop(bool enabled)
    {
        _isAlwaysOnTop = enabled;
        ApplyAlwaysOnTopToPresenter();
        NotifyStateChanged();
    }

    public void ToggleAlwaysOnTop() => SetAlwaysOnTop(!_isAlwaysOnTop);

    public void SetFullScreen(bool enabled)
    {
        if (_window?.AppWindow is not { } appWindow)
        {
            return;
        }

        if (enabled)
        {
            RestoreMinWindowSize();
            appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        else
        {
            RestoreOverlapped();
        }
    }

    public void ToggleFullScreen() => SetFullScreen(!IsFullScreen);

    public void SetCompactOverlay(bool enabled, double rasterizationScale = 1.0)
    {
        if (_window?.AppWindow is not { } appWindow)
        {
            return;
        }

        if (enabled)
        {
            if (_window is WindowEx windowEx)
            {
                if (!_hasSavedMinSize)
                {
                    _savedMinWidth = windowEx.MinWidth;
                    _savedMinHeight = windowEx.MinHeight;
                    _hasSavedMinSize = true;
                }

                windowEx.MinWidth = 340;
                windowEx.MinHeight = 200;
            }

            appWindow.SetPresenter(AppWindowPresenterKind.CompactOverlay);

            var scale = rasterizationScale > 0 ? rasterizationScale : 1.0;
            appWindow.Resize(new SizeInt32(
                (int)Math.Round(460 * scale),
                (int)Math.Round(268 * scale)));
        }
        else
        {
            RestoreOverlapped();
        }
    }

    public void ToggleCompactOverlay(double rasterizationScale = 1.0)
        => SetCompactOverlay(!IsCompactOverlay, rasterizationScale);

    public void RestoreOverlapped()
    {
        if (_window?.AppWindow is { } appWindow &&
            appWindow.Presenter.Kind != AppWindowPresenterKind.Overlapped)
        {
            appWindow.SetPresenter(AppWindowPresenterKind.Default);
        }

        RestoreMinWindowSize();
        ApplyAlwaysOnTopToPresenter();
        NotifyStateChanged();
    }

    private void ApplyAlwaysOnTopToPresenter()
    {
        if (_window?.AppWindow?.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = _isAlwaysOnTop;
        }
    }

    private void RestoreMinWindowSize()
    {
        if (_hasSavedMinSize && _window is WindowEx windowEx)
        {
            windowEx.MinWidth = _savedMinWidth;
            windowEx.MinHeight = _savedMinHeight;
            _hasSavedMinSize = false;
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPresenterChange)
        {
            if (sender.Presenter.Kind == AppWindowPresenterKind.Overlapped)
            {
                RestoreMinWindowSize();
                ApplyAlwaysOnTopToPresenter();
            }

            NotifyStateChanged();
        }
    }

    private void NotifyStateChanged()
    {
        var kind = _window?.AppWindow?.Presenter.Kind ?? AppWindowPresenterKind.Overlapped;
        WindowStateChanged?.Invoke(this, new WindowStateSnapshot(
            _isAlwaysOnTop,
            kind == AppWindowPresenterKind.FullScreen,
            kind == AppWindowPresenterKind.CompactOverlay,
            kind));
    }
}
