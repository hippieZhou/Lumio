// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System.Diagnostics;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Notifications;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Services;
using Lumio.WinUI.Services.Notifications;
using Lumio.WinUI.Services.Notifications.Models;
using Lumio.WinUI.Services.Settings;

namespace Lumio.WinUI;

// To learn more about WinUI 3, see https://docs.microsoft.com/windows/apps/winui/winui3/.
public partial class App : Microsoft.UI.Xaml.Application
{
    public IHost Host { get; }

    public static T GetService<T>()
        where T : class
    {
        if ((Current as App)!.Host.Services.GetService(typeof(T)) is not T service)
        {
            throw new ArgumentException($"{typeof(T)} needs to be registered in DependencyInjection.cs.");
        }

        return service;
    }

    public static Window MainWindow { get; private set; } = null!;

    public App()
    {
        // Pre-apply persisted theme BEFORE InitializeComponent() so controls resolve
        // the right ThemeDictionaries on first load.
        PreloadRequestedTheme();

        InitializeComponent();

        Host = Microsoft.Extensions.Hosting.Host
            .CreateDefaultBuilder()
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureServices((context, services) => services.RegisterAll(context))
            .Build();

        SetupGlobalExceptionHandlers();
    }

    private void PreloadRequestedTheme()
    {
        var savedTheme = LocalSettingsService.TryReadRawStringSync(ThemeSettings.ThemeSettingsKey);
        if (Enum.TryParse<ElementTheme>(savedTheme, ignoreCase: true, out var theme))
        {
            if (theme == ElementTheme.Light)
            {
                RequestedTheme = ApplicationTheme.Light;
            }
            else if (theme == ElementTheme.Dark)
            {
                RequestedTheme = ApplicationTheme.Dark;
            }
        }
        else
        {
            // Default to Dark theme for Lumio Active Theater.
            RequestedTheme = ApplicationTheme.Dark;
        }
    }

    protected async override void OnLaunched(LaunchActivatedEventArgs args)
    {
        UIHelper.Initialize(DispatcherQueue.GetForCurrentThread());

        var instance = AppInstance.FindOrRegisterForKey("Lumio");
        if (!instance.IsCurrent)
        {
            GetService<ILogger<App>>().LogInformation("Not main instance, redirecting.");

            var activatedArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
            await instance.RedirectActivationToAsync(activatedArgs);

            Current.Exit();
            return;
        }

        instance.Activated += OnAppActivated;

        var mainWindow = GetService<MainWindow>();
        MainWindow = mainWindow;

        await Task.Run(() => Host.StartAsync());
        await GetService<IActivationService>().ActivateAsync(args);
        mainWindow.Activate();
    }

    private async void OnAppActivated(object? sender, AppActivationArguments args)
    {
        await UIHelper.ExecuteOnUIThreadAsync(() =>
        {
            if (MainWindow is WindowEx window)
            {
                window.Show();
                if (window.WindowState == WindowState.Minimized)
                {
                    window.WindowState = WindowState.Normal;
                }

                window.BringToFront();
            }
        });
    }

    private void SetupGlobalExceptionHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                LogException("AppDomain.UnhandledException", ex);
            }
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogException("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };

        UnhandledException += (_, e) =>
        {
            LogException("Application.UnhandledException", e.Exception);
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }

            e.Handled = true;
        };
    }

    private static void LogException(string source, Exception ex)
    {
        var message = $"[{source}] {ex?.GetType().Name}: {ex?.Message}";
        GetService<ILogger<App>>().LogError(ex, message);
    }
}
