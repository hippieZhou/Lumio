// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using Lumio.WinUI.Contracts.Services;

namespace Lumio.WinUI.Contracts.ViewModels;

public abstract class ViewModelBase : ObservableRecipient, INavigationAware
{
    public virtual void OnNavigatedFrom()
    {
    }

    public virtual void OnNavigatedTo(object parameter)
    {

    }
}
