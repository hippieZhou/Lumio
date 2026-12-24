// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.ViewModels;

namespace Lumio.WinUI.Activation;

public class DefaultActivationHandler : ActivationHandler<LaunchActivatedEventArgs>
{
    private readonly INavigationService _navigationService;

    public DefaultActivationHandler(INavigationService navigationService)
    {
        _navigationService = navigationService;
    }

    protected override bool CanHandleInternal(LaunchActivatedEventArgs args)
    {
        // Only navigate when a Shell Frame is attached and empty.
        return _navigationService.Frame is not null && _navigationService.Frame.Content == null;
    }

    protected async override Task HandleInternalAsync(LaunchActivatedEventArgs args)
    {
        _navigationService.NavigateTo(typeof(MainViewModel).FullName!, args.Arguments);

        await Task.CompletedTask;
    }
}
