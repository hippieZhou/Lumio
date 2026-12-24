// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.Mvvm.Messaging;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Models;
using Lumio.WinUI.Services;
using Lumio.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using CursorNative = Windows.Win32.PInvoke;

namespace Lumio.WinUI.Views;

/// <summary>
/// Active Theater main page featuring:
/// - 3-layer Z-Index composition (SwapChainPanel video canvas, floating Acrylic drawer, pill control dock, floating titlebar)
/// - 3-second inactivity auto-hide via DispatcherTimer + cursor hiding
/// - CompactOverlay (PiP), FullScreen, and Always-On-Top window transitions via IWindowService
/// </summary>
public sealed partial class MainPage : Page
{
    private readonly IWindowService _windowService;
    private readonly LibVlcPlaybackEngine _playbackEngine;
    private readonly IMessenger _messenger;
    private readonly DispatcherTimer _inactivityTimer;
    private readonly DispatcherTimer _liveClockTimer;

    private Point _lastPointerPosition;
    private bool _hasLastPointerPosition;
    private bool _isPointerInsideWindow;
    private bool _isPointerOverDrawer;
    private bool _isPointerOverCapsule;
    private bool _isDrawerHiddenByIdle;
    private bool _isCapsuleHiddenByIdle;
    private bool _isCursorHidden;
    private bool _isInputFocused;
    private int _openFlyoutCount;

    public MainViewModel ViewModel { get; }

    public MainPage()
    {
        ViewModel = App.GetService<MainViewModel>();
        _windowService = App.GetService<IWindowService>();
        _playbackEngine = App.GetService<LibVlcPlaybackEngine>();
        _messenger = App.GetService<IMessenger>();

        InitializeComponent();

        // 3-second mouse inactivity auto-hide timer
        _inactivityTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3),
        };
        _inactivityTimer.Tick += OnInactivityTimerTick;

        // 1-second LIVE duration clock timer
        _liveClockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1),
        };
        _liveClockTimer.Tick += OnLiveClockTimerTick;

        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
        VideoStageLayer.SizeChanged += OnVideoStageSizeChanged;
    }

    private void OnVideoSurfaceInitialized(object? sender, string[] swapChainOptions)
    {
        var scale = VideoStageLayer.XamlRoot?.RasterizationScale ?? 1.0;
        _ = _playbackEngine.AttachVideoViewAsync(
            VideoStageLayer.VideoView,
            swapChainOptions,
            VideoStageLayer.ActualWidth * scale,
            VideoStageLayer.ActualHeight * scale);
    }

    private void OnVideoStageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var scale = VideoStageLayer.XamlRoot?.RasterizationScale ?? 1.0;
        _playbackEngine.UpdateViewportSize(e.NewSize.Width * scale, e.NewSize.Height * scale);
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        if (App.MainWindow is { } mainWindow)
        {
            _windowService.Attach(mainWindow);
            mainWindow.Activated += OnMainWindowActivated;
        }

        _liveClockTimer.Start();
        RestartInactivityTimer();

        await ViewModel.InitializeAsync();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _inactivityTimer.Stop();
        _inactivityTimer.Tick -= OnInactivityTimerTick;

        _liveClockTimer.Stop();
        _liveClockTimer.Tick -= OnLiveClockTimerTick;

        RestoreCursorVisibility();
        ElementCompositionPreview.SetImplicitHideAnimation(ChannelDrawerBorder, null);
        ViewModel.Detach();

        if (App.MainWindow is { } mainWindow)
        {
            mainWindow.Activated -= OnMainWindowActivated;
        }

        Loaded -= OnPageLoaded;
        Unloaded -= OnPageUnloaded;
        VideoStageLayer.SizeChanged -= OnVideoStageSizeChanged;
    }

    private void OnMainWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            RestoreCursorVisibility();
        }
        else
        {
            ShowOverlayChrome();
            RestartInactivityTimer();
        }
    }

    private void OnTheaterPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        _isPointerInsideWindow = true;
        var currentPoint = e.GetCurrentPoint(this).Position;

        if (_hasLastPointerPosition &&
            Math.Abs(currentPoint.X - _lastPointerPosition.X) < 1.5 &&
            Math.Abs(currentPoint.Y - _lastPointerPosition.Y) < 1.5)
        {
            return;
        }

        _lastPointerPosition = currentPoint;
        _hasLastPointerPosition = true;

        ShowOverlayChrome();
        RestartInactivityTimer();
    }

    private void OnTheaterPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _isPointerInsideWindow = true;
        ShowOverlayChrome();
        RestartInactivityTimer();
    }

    private void OnTheaterPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerInsideWindow = false;
        _isPointerOverDrawer = false;
        _isPointerOverCapsule = false;
        RestoreCursorVisibility();
    }

    private void OnDrawerPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverDrawer = true;
        ShowDrawer();
    }

    private void OnDrawerPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverDrawer = false;
        RestartInactivityTimer();
    }

    private void OnCapsulePointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverCapsule = true;
        ShowCapsule();
    }

    private void OnCapsulePointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverCapsule = false;
        RestartInactivityTimer();
    }

    private void OnInactivityTimerTick(object? sender, object e)
    {
        if (_openFlyoutCount > 0 || _isInputFocused)
        {
            return;
        }

        _inactivityTimer.Stop();
        HideOverlayChrome();
    }

    private void OnLiveClockTimerTick(object? sender, object e)
    {
        ViewModel.Playback.TickLiveClock();
    }

    private void RestartInactivityTimer()
    {
        _inactivityTimer.Stop();
        if (_openFlyoutCount == 0 && !_isInputFocused)
        {
            _inactivityTimer.Start();
        }
    }

    private void ShowOverlayChrome()
    {
        RestoreCursorVisibility();
        ShowDrawer();
        ShowCapsule();
        _messenger.Send(new TheaterChromeVisibilityMessage(true));
    }

    private void ShowDrawer()
    {
        RestoreCursorVisibility();
        if (!_isDrawerHiddenByIdle)
        {
            return;
        }

        _isDrawerHiddenByIdle = false;
        ChannelDrawerBorder.Visibility = ViewModel.Chrome.DrawerVisibility;
    }

    private void ShowCapsule()
    {
        RestoreCursorVisibility();
        if (!_isCapsuleHiddenByIdle)
        {
            return;
        }

        _isCapsuleHiddenByIdle = false;
        FloatingControlCapsule.Opacity = 1;
        FloatingControlCapsule.IsHitTestVisible = true;
    }

    private void HideOverlayChrome()
    {
        if (!_isPointerOverDrawer && !_isDrawerHiddenByIdle)
        {
            _isDrawerHiddenByIdle = true;
            ChannelDrawerBorder.Visibility = Visibility.Collapsed;
        }

        if (!_isPointerOverCapsule && !_isCapsuleHiddenByIdle)
        {
            _isCapsuleHiddenByIdle = true;
            FloatingControlCapsule.Opacity = 0;
            FloatingControlCapsule.IsHitTestVisible = false;
        }

        if (_isPointerInsideWindow && !_isPointerOverDrawer && !_isPointerOverCapsule)
        {
            HideCursor();
            _messenger.Send(new TheaterChromeVisibilityMessage(false));
        }
    }

    private void HideCursor()
    {
        if (_isCursorHidden)
        {
            return;
        }

        _isCursorHidden = true;
        _ = CursorNative.ShowCursor(false);
    }

    private void RestoreCursorVisibility()
    {
        if (!_isCursorHidden)
        {
            return;
        }

        _isCursorHidden = false;
        _ = CursorNative.ShowCursor(true);
    }

    private void OnInteractiveInputGotFocus(object? sender, EventArgs e)
    {
        _isInputFocused = true;
        _inactivityTimer.Stop();
        ShowOverlayChrome();
    }

    private void OnInteractiveInputLostFocus(object? sender, EventArgs e)
    {
        _isInputFocused = false;
        RestartInactivityTimer();
    }

    private void OnControlFlyoutOpened(object? sender, EventArgs e)
    {
        _openFlyoutCount++;
        _inactivityTimer.Stop();
        ShowOverlayChrome();
    }

    private void OnControlFlyoutClosed(object? sender, EventArgs e)
    {
        _openFlyoutCount = Math.Max(0, _openFlyoutCount - 1);
        RestartInactivityTimer();
    }

    private void OnSearchShortcutInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.Chrome.IsCompactOverlay)
        {
            return;
        }

        ViewModel.Chrome.IsDrawerOpen = true;
        ShowOverlayChrome();
        ChannelDrawerBorder.FocusSearchBox();
        args.Handled = true;
    }

    private void OnSpaceShortcutInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is TextBox or AutoSuggestBox)
        {
            return;
        }

        ViewModel.Playback.TogglePlayPauseCommand.Execute(null);
        args.Handled = true;
    }

    private void OnEscapeShortcutInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.Chrome.IsFullScreen || ViewModel.Chrome.IsCompactOverlay)
        {
            _windowService.RestoreOverlapped();
            args.Handled = true;
        }
    }

    private async void OnPreviousChannelShortcutInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (IsTextOrListControlFocused())
        {
            return;
        }

        await ViewModel.PreviousChannelCommand.ExecuteAsync(null);
        args.Handled = true;
    }

    private async void OnNextChannelShortcutInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (IsTextOrListControlFocused())
        {
            return;
        }

        await ViewModel.NextChannelCommand.ExecuteAsync(null);
        args.Handled = true;
    }

    private void OnVideoStageDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        ViewModel.Chrome.ToggleFullScreenCommand.Execute(null);
        e.Handled = true;
    }

    private void OnVideoStagePointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(VideoStageLayer).Properties.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        var step = delta > 0 ? 5.0 : -5.0;
        ViewModel.Playback.Volume = Math.Clamp(ViewModel.Playback.Volume + step, 0, 100);
        ShowOverlayChrome();
        RestartInactivityTimer();
        e.Handled = true;
    }

    private bool IsTextOrListControlFocused()
    {
        if (XamlRoot is null)
        {
            return false;
        }

        return FocusManager.GetFocusedElement(XamlRoot) is TextBox or AutoSuggestBox or ComboBox;
    }
}
