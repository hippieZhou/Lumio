// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services;

public interface INavigationAware
{
    public void OnNavigatedTo(object parameter);

    public void OnNavigatedFrom();
}
