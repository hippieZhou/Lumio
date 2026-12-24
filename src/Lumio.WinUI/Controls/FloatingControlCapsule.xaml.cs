// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.WinUI;
using System.ComponentModel;
using System.Reflection;
using Lumio.Application.Contracts.Services;
using Lumio.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lumio.WinUI.Controls;

/// <summary>
/// Bottom-center floating Acrylic pill control bar for Lumio Active Theater.
/// </summary>
public sealed partial class FloatingControlCapsule : UserControl
{
    public event EventHandler? ControlFlyoutOpened;

    public event EventHandler? ControlFlyoutClosed;

    public FloatingControlCapsule()
    {
        InitializeComponent();
    }

    [GeneratedDependencyProperty]
    public partial MainViewModel? ViewModel { get; set; }

    private void OnFlyoutOpened(object sender, object e)
    {
        ControlFlyoutOpened?.Invoke(this, EventArgs.Empty);
    }

    private void OnFlyoutClosed(object sender, object e)
    {
        ControlFlyoutClosed?.Invoke(this, EventArgs.Empty);
    }

    private void OnLineMenuOpening(object sender, object e)
    {
        if (sender is not MenuFlyout menuFlyout || ViewModel is null)
        {
            return;
        }

        var playback = ViewModel.Playback;
        menuFlyout.Items.Clear();
        foreach (var line in playback.AvailableLines)
        {
            var captured = line;
            var item = new RadioMenuFlyoutItem
            {
                Text = captured.DisplayLabel,
                GroupName = "StreamLineGroup",
                IsChecked = ReferenceEquals(captured, playback.CurrentLine) ||
                            string.Equals(captured.DisplayLabel, playback.ActiveLineLabel, StringComparison.Ordinal),
            };
            item.Click += async (_, _) => await playback.SwitchLineCommand.ExecuteAsync(captured);
            menuFlyout.Items.Add(item);
        }
    }

    private void OnQualityMenuOpening(object sender, object e)
    {
        if (sender is not MenuFlyout menuFlyout || ViewModel is null)
        {
            return;
        }

        var playback = ViewModel.Playback;
        menuFlyout.Items.Clear();
        foreach (var mode in playback.AvailableFillModes)
        {
            var captured = mode;
            var label = captured switch
            {
                VideoFillMode.UniformToFill => "FillMode_UniformToFill".GetLocalized(),
                VideoFillMode.Uniform => "FillMode_Uniform".GetLocalized(),
                VideoFillMode.Fill => "FillMode_Fill".GetLocalized(),
                _ => captured.ToString(),
            };

            var item = new RadioMenuFlyoutItem
            {
                Text = label,
                GroupName = "VideoFillModeGroup",
                IsChecked = captured == playback.SelectedFillMode,
            };
            item.Click += (_, _) => playback.SelectFillModeCommand.Execute(captured);
            menuFlyout.Items.Add(item);
        }
    }

    private void OnCompactOverlayButtonClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        var scale = XamlRoot?.RasterizationScale ?? 1.0;
        ViewModel.Chrome.ToggleCompactOverlayCommand.Execute(scale);
    }
}
