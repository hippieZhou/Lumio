// Copyright (c) hippieZhou. All rights reserved.

using System.Windows.Input;
using LibVLCSharp.Platforms.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lumio.WinUI.Controls;

/// <summary>
/// Full-bleed video viewport hosting the native LibVLCSharp <see cref="VideoView"/>,
/// an ambient standby backdrop, an overlay <see cref="Canvas"/>, a buffering indicator, and an error/retry overlay.
/// </summary>
public sealed partial class PlayerViewport : UserControl
{
    public static readonly DependencyProperty ChannelNameProperty = DependencyProperty.Register(
        nameof(ChannelName),
        typeof(string),
        typeof(PlayerViewport),
        new PropertyMetadata("Lumio 映流"));

    public static readonly DependencyProperty ProgramTitleProperty = DependencyProperty.Register(
        nameof(ProgramTitle),
        typeof(string),
        typeof(PlayerViewport),
        new PropertyMetadata("光影流动，桌面上的纯净电视剧场。"));

    public static readonly DependencyProperty IsBufferingProperty = DependencyProperty.Register(
        nameof(IsBuffering),
        typeof(bool),
        typeof(PlayerViewport),
        new PropertyMetadata(false));

    public static readonly DependencyProperty IsVideoPlayingProperty = DependencyProperty.Register(
        nameof(IsVideoPlaying),
        typeof(bool),
        typeof(PlayerViewport),
        new PropertyMetadata(false));

    public static readonly DependencyProperty BufferingMessageProperty = DependencyProperty.Register(
        nameof(BufferingMessage),
        typeof(string),
        typeof(PlayerViewport),
        new PropertyMetadata("正在连接超高清直播流..."));

    public static readonly DependencyProperty HasErrorProperty = DependencyProperty.Register(
        nameof(HasError),
        typeof(bool),
        typeof(PlayerViewport),
        new PropertyMetadata(false));

    public static readonly DependencyProperty ErrorMessageProperty = DependencyProperty.Register(
        nameof(ErrorMessage),
        typeof(string),
        typeof(PlayerViewport),
        new PropertyMetadata("直播流连接失败或已失效"));

    public static readonly DependencyProperty RetryCommandProperty = DependencyProperty.Register(
        nameof(RetryCommand),
        typeof(ICommand),
        typeof(PlayerViewport),
        new PropertyMetadata(null));

    public event EventHandler<string[]>? VideoSurfaceInitialized;

    public PlayerViewport()
    {
        InitializeComponent();
    }

    public string ChannelName
    {
        get => (string)GetValue(ChannelNameProperty);
        set => SetValue(ChannelNameProperty, value);
    }

    public string ProgramTitle
    {
        get => (string)GetValue(ProgramTitleProperty);
        set => SetValue(ProgramTitleProperty, value);
    }

    public bool IsBuffering
    {
        get => (bool)GetValue(IsBufferingProperty);
        set => SetValue(IsBufferingProperty, value);
    }

    public bool IsVideoPlaying
    {
        get => (bool)GetValue(IsVideoPlayingProperty);
        set => SetValue(IsVideoPlayingProperty, value);
    }

    public string BufferingMessage
    {
        get => (string)GetValue(BufferingMessageProperty);
        set => SetValue(BufferingMessageProperty, value);
    }

    public bool HasError
    {
        get => (bool)GetValue(HasErrorProperty);
        set => SetValue(HasErrorProperty, value);
    }

    public string ErrorMessage
    {
        get => (string)GetValue(ErrorMessageProperty);
        set => SetValue(ErrorMessageProperty, value);
    }

    public ICommand? RetryCommand
    {
        get => (ICommand?)GetValue(RetryCommandProperty);
        set => SetValue(RetryCommandProperty, value);
    }

    public VideoView VideoView => PrimaryVideoView;

    public Canvas OverlayCanvas => VideoOverlayCanvas;

    public static Visibility ToVisibility(bool value)
        => value ? Visibility.Visible : Visibility.Collapsed;

    public static double ToVideoOpacity(bool isVideoPlaying)
        => isVideoPlaying ? 1.0 : 0.0;

    public static Visibility ToStandbyVisibility(bool isVideoPlaying, bool hasError)
        => !isVideoPlaying && !hasError ? Visibility.Visible : Visibility.Collapsed;

    public static bool IsStandbyActive(bool isVideoPlaying, bool hasError)
        => !isVideoPlaying && !hasError;

    private void OnPrimaryVideoViewInitialized(object? sender, InitializedEventArgs e)
    {
        VideoSurfaceInitialized?.Invoke(this, e.SwapChainOptions);
    }
}
