// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml.Controls;
using Lumio.WinUI.Contracts.ViewModels;

namespace Lumio.WinUI.Options;

public class PageMappingOptions
{
    private readonly Dictionary<string, Type> _pages = new();

    public Type GetPageType(string key)
    {
        Type? pageType;
        lock (_pages)
        {
            if (!_pages.TryGetValue(key, out pageType))
            {
                throw new ArgumentException($"Page not found: {key}. Did you forget to call PageMappingOptions.Configure?");
            }
        }

        return pageType;
    }

    public void Configure<VM, V>()
        where VM : ViewModelBase
        where V : Page
    {
        lock (_pages)
        {
            var key = typeof(VM).FullName!;
            if (_pages.ContainsKey(key))
            {
                throw new ArgumentException($"The key {key} is already configured in PageMappingOptions");
            }

            var type = typeof(V);
            if (_pages.ContainsValue(type))
            {
                throw new ArgumentException($"This type is already configured with key {_pages.First(p => p.Value == type).Key}");
            }

            _pages.Add(key, type);
        }
    }

}
