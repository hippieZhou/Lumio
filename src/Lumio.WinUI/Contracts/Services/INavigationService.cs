// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;

namespace Lumio.WinUI.Contracts.Services;

public interface INavigationService
{
    public event NavigatedEventHandler Navigated;

    public bool CanGoBack
    {
        get;
    }

    public Frame? Frame
    {
        get; set;
    }

    public bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false, NavigationTransitionInfo? transitionInfo = null);

    public bool GoBack(NavigationTransitionInfo? transitionInfo = null);
}
