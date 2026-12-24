// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.Mvvm.Messaging;
using Lumio.Application;
using Lumio.Application.Contracts.Services;
using Lumio.Infrastructure;
using Lumio.WinUI.Activation;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Notifications;
using Lumio.WinUI.Contracts.Services.Settings;
using Lumio.WinUI.Contracts.ViewModels;
using Lumio.WinUI.Controls;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Lumio.WinUI.Options;
using Lumio.WinUI.Services;
using Lumio.WinUI.Services.Notifications;
using Lumio.WinUI.Services.Settings;
using Lumio.WinUI.ViewModels;
using Lumio.WinUI.ViewModels.ControlViewModels;
using Lumio.WinUI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;
using Serilog.Events;

namespace Lumio.WinUI;

public static class DependencyInjection
{
    public static IServiceCollection RegisterAll(
        this IServiceCollection services,
        HostBuilderContext context)
    {
        services
            .AddApplication()
            .AddInfrastructure(AppPaths.GetLocalFolderPath(), AppPaths.DefaultDatabaseFileName)
            .AddActivationHandlers()
            .AddWinUIServices()
            .AddSettings()
            .AddNotification()
            .AddMvvm()
            .AddConfigurations()
            .AddSerilog();

        return services;
    }

    private static IServiceCollection AddActivationHandlers(this IServiceCollection services)
    {
        services.AddTransient<ActivationHandler<LaunchActivatedEventArgs>, DefaultActivationHandler>();
        return services;
    }

    private static IServiceCollection AddWinUIServices(this IServiceCollection services)
    {
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.AddSingleton<IAppEventPublisher, MessengerEventPublisher>();

        services.AddSingleton<IActivationService, ActivationService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IWindowService, WindowService>();

        // Single-instance LibVLCSharp WinUI playback engine
        services.AddSingleton<LibVlcPlaybackEngine>();
        services.AddSingleton<IPlaybackEngine>(sp => sp.GetRequiredService<LibVlcPlaybackEngine>());
        services.AddSingleton<IPlaybackEngineService>(sp => sp.GetRequiredService<LibVlcPlaybackEngine>());

        return services;
    }

    private static IServiceCollection AddMvvm(this IServiceCollection services)
    {
        // Main Window
        services.AddSingleton<MainWindow>();

        services.AddSingleton<ShellViewModel>().AddSingleton<ShellPage>();

        // Views and ViewModels
        services.ConfigureMvvm<MainViewModel, MainPage>();

        // Controls and Control ViewModels
        services.AddTransient<ChannelDrawerViewModel>();
        services.AddTransient<PlaybackControlViewModel>();
        services.AddTransient<TheaterChromeViewModel>();
        services.AddTransient<SettingsViewModel>().AddTransient<SettingsDialog>();

        return services;
    }

    private static IServiceCollection ConfigureMvvm<TViewModel, TPage>(this IServiceCollection services)
        where TViewModel : ViewModelBase
        where TPage : Page
    {
        services.AddTransient<TViewModel>();
        services.AddTransient<TPage>();
        services.Configure<PageMappingOptions>(opts => opts.Configure<TViewModel, TPage>());
        return services;
    }

    private static IServiceCollection AddSerilog(this IServiceCollection services)
    {
        Log.Logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Enrich.WithProperty("SourceContext", "Lumio")
            .Enrich.WithProperty("AppVersion", RuntimeHelper.AppVersion)
            .Enrich.WithProperty("OsVersion", RuntimeHelper.OsVersion)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .WriteTo.File(
                path: AppPaths.GetLogFilePath(),
                restrictedToMinimumLevel: LogEventLevel.Information,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true,
                outputTemplate: "[{Timestamp:yyyy/MM/dd HH:mm:ss.fff} {Level:u3}] ({SourceContext}) {Message:lj}{NewLine}{Exception}")
            .WriteTo.Debug(
                outputTemplate: "[{Timestamp:yyyy/MM/dd HH:mm:ss.fff} {Level:u3}] ({SourceContext}) {Message:lj}{NewLine}{Exception}",
                restrictedToMinimumLevel: LogEventLevel.Debug)
            .CreateLogger();

        services.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(Log.Logger, dispose: true);
        });

        return services;
    }

    private static IServiceCollection AddSettings(this IServiceCollection services)
    {
        services.AddSingleton<ILocalSettingsService, LocalSettingsService>();
        services.AddSingleton<IThemeSettings, ThemeSettings>();
        services.AddSingleton<ILanguageSettings, LanguageSettings>();
        services.AddSingleton<IStartupSettings, StartupSettings>();
        services.AddSingleton<IActiveSourceSettings, ActiveSourceSettings>();
        services.AddSingleton<IPlaybackVolumeSettings, PlaybackVolumeSettings>();
        services.AddSingleton<ILastPlayedChannelSettings, LastPlayedChannelSettings>();
        return services;
    }

    private static IServiceCollection AddNotification(this IServiceCollection services)
    {
        services.AddSingleton<INotificationService, NotificationService>();
        return services;
    }

    private static IServiceCollection AddConfigurations(this IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<LocalSettingsOptions>, LocalSettingsValidation>();
        services.AddOptionsWithValidateOnStart<LocalSettingsOptions>()
            .BindConfiguration(nameof(LocalSettingsOptions));
        return services;
    }
}
