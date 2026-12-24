// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Lumio.WinUI.Contracts.Services;

public sealed record WindowStateSnapshot(
    bool IsAlwaysOnTop,
    bool IsFullScreen,
    bool IsCompactOverlay,
    AppWindowPresenterKind PresenterKind);

/// <summary>
/// Centralizes WinUIEx / AppWindow management for Lumio Active Theater:
/// Always-On-Top, FullScreen, and CompactOverlay (PiP).
/// </summary>
public interface IWindowService
{
    bool IsAlwaysOnTop { get; }

    bool IsFullScreen { get; }

    bool IsCompactOverlay { get; }

    event EventHandler<WindowStateSnapshot>? WindowStateChanged;

    void Attach(Window window);

    void SetAlwaysOnTop(bool enabled);

    void ToggleAlwaysOnTop();

    void SetFullScreen(bool enabled);

    void ToggleFullScreen();

    void SetCompactOverlay(bool enabled, double rasterizationScale = 1.0);

    void ToggleCompactOverlay(double rasterizationScale = 1.0);

    void RestoreOverlapped();
}
