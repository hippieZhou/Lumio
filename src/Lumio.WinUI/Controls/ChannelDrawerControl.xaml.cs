// Copyright (c) hippieZhou. All rights reserved.

using System.ComponentModel;
using Lumio.WinUI.Models;
using Lumio.WinUI.ViewModels.ControlViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Lumio.WinUI.Controls;

/// <summary>
/// Left-docked floating Acrylic channel drawer with search box, category SelectorBar,
/// SwitchPresenter channel list / empty-state guide, and active subscription source selector.
/// </summary>
public sealed partial class ChannelDrawerControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel),
        typeof(ChannelDrawerViewModel),
        typeof(ChannelDrawerControl),
        new PropertyMetadata(null, OnViewModelChanged));

    private ChannelDrawerViewModel? _subscribedViewModel;
    private Guid? _lastScrolledChannelId;
    private bool _suppressNextItemInvoke;
    private bool _scrollScheduled;

    public event EventHandler? SearchInputGotFocus;

    public event EventHandler? SearchInputLostFocus;

    public event EventHandler? SourceDropDownOpened;

    public event EventHandler? SourceDropDownClosed;

    public ChannelDrawerControl()
    {
        InitializeComponent();
        Unloaded += OnControlUnloaded;
    }

    public ChannelDrawerViewModel? ViewModel
    {
        get => (ChannelDrawerViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public void FocusSearchBox()
    {
        ChannelSearchBox.Focus(FocusState.Programmatic);
    }

    public static Visibility ToInverseVisibility(bool value)
        => value ? Visibility.Collapsed : Visibility.Visible;

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ChannelDrawerControl control)
        {
            control.AttachViewModel(e.NewValue as ChannelDrawerViewModel);
        }
    }

    private void AttachViewModel(ChannelDrawerViewModel? viewModel)
    {
        DetachViewModel();

        if (viewModel is null)
        {
            return;
        }

        _subscribedViewModel = viewModel;
        _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        _lastScrolledChannelId = null;

        ScheduleScrollToCurrentChannel();
    }

    private void DetachViewModel()
    {
        if (_subscribedViewModel is null)
        {
            return;
        }

        _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _subscribedViewModel = null;
    }

    private void OnControlUnloaded(object sender, RoutedEventArgs e)
    {
        DetachViewModel();
        Unloaded -= OnControlUnloaded;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChannelDrawerViewModel.ActiveChannel)
            or nameof(ChannelDrawerViewModel.HasChannels)
            or nameof(ChannelDrawerViewModel.ChannelListState)
            or nameof(ChannelDrawerViewModel.FilteredChannels))
        {
            if (e.PropertyName == nameof(ChannelDrawerViewModel.FilteredChannels))
            {
                _lastScrolledChannelId = null;
            }

            ScheduleScrollToCurrentChannel();
        }
    }

    private void OnChannelListViewLoaded(object sender, RoutedEventArgs e)
    {
        _lastScrolledChannelId = null;
        ScheduleScrollToCurrentChannel();
    }

    private void ScheduleScrollToCurrentChannel()
    {
        if (_scrollScheduled)
        {
            return;
        }

        _scrollScheduled = true;
        DispatcherQueue?.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _scrollScheduled = false;
            ScrollToCurrentChannel();
        });
    }

    private void ScrollToCurrentChannel()
    {
        if (ViewModel?.ActiveChannel is not { } current ||
            ChannelListView is null ||
            !ChannelListView.IsLoaded ||
            ViewModel.FilteredChannels.Count == 0)
        {
            return;
        }

        if (_lastScrolledChannelId == current.Id)
        {
            return;
        }

        var index = -1;
        for (var i = 0; i < ViewModel.FilteredChannels.Count; i++)
        {
            if (ViewModel.FilteredChannels[i].Id == current.Id)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return;
        }

        _lastScrolledChannelId = current.Id;
        try
        {
            ChannelListView.ScrollIntoView(ViewModel.FilteredChannels[index], ScrollIntoViewAlignment.Default);
        }
        catch
        {
            // Ignore transient layout state while ListView is rebinding.
        }
    }

    private void OnSearchBoxGotFocus(object sender, RoutedEventArgs e)
    {
        SearchInputGotFocus?.Invoke(this, EventArgs.Empty);
    }

    private void OnSearchBoxLostFocus(object sender, RoutedEventArgs e)
    {
        SearchInputLostFocus?.Invoke(this, EventArgs.Empty);
    }

    private void OnSourceComboBoxDropDownOpened(object? sender, object e)
    {
        SourceDropDownOpened?.Invoke(this, EventArgs.Empty);
    }

    private void OnSourceComboBoxDropDownClosed(object? sender, object e)
    {
        SourceDropDownClosed?.Invoke(this, EventArgs.Empty);
    }

    private void OnCategoryChipClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Microsoft.UI.Xaml.Controls.Primitives.ToggleButton clicked ||
            clicked.Tag is not string categoryKey)
        {
            return;
        }

        // Prevent unchecking the already active category chip.
        clicked.IsChecked = true;
        ViewModel?.SetCategory(categoryKey);
    }

    private async void OnChannelItemClick(object sender, ItemClickEventArgs e)
    {
        if (_suppressNextItemInvoke)
        {
            _suppressNextItemInvoke = false;
            return;
        }

        if (ViewModel is not null && e.ClickedItem is ChannelItemViewModel channel)
        {
            await ViewModel.SelectChannelCommand.ExecuteAsync(channel);
        }
    }

    private void OnFavoriteButtonTapped(object sender, TappedRoutedEventArgs e)
    {
        // Stop Tapped from bubbling to ItemContainer and firing ItemsView.ItemInvoked.
        e.Handled = true;
    }

    private async void OnFavoriteButtonClick(object sender, RoutedEventArgs e)
    {
        _suppressNextItemInvoke = true;
        DispatcherQueue?.TryEnqueue(DispatcherQueuePriority.Low, () => _suppressNextItemInvoke = false);

        if (ViewModel is not null && sender is FrameworkElement { Tag: ChannelItemViewModel channel })
        {
            await ViewModel.ToggleFavoriteCommand.ExecuteAsync(channel);
        }
    }

    private void OnChannelLogoImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (sender is Image image)
        {
            image.Visibility = Visibility.Collapsed;
            if (image.Parent is Grid parent && parent.Children.FirstOrDefault() is TextBlock fallbackText)
            {
                fallbackText.Visibility = Visibility.Visible;
            }
        }
    }
}
