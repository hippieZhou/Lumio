// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Application.Contracts.Persistence;
using Lumio.Application.Contracts.Services;
using Lumio.WinUI.Activation;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Settings;
using Lumio.WinUI.Views;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;

namespace Lumio.WinUI.Services;

/// <summary>
/// Unified application startup pipeline:
/// 1. Background data and settings initialization (DB migrate/seed + settings load)
/// 2. Shell mount and pre-activation theme application (MUST precede HandleActivationAsync and Activate)
/// 3. Navigation activation and MainWindow.Activate()
/// 4. Non-blocking post-startup tasks
/// </summary>
public sealed class ActivationService : IActivationService
{
    private readonly ActivationHandler<LaunchActivatedEventArgs> _defaultHandler;
    private readonly IEnumerable<IActivationHandler> _activationHandlers;
    private readonly IDatabaseInitializer _databaseInitializer;
    private readonly IThemeSettings _themeSelectorService;
    private readonly ILanguageSettings _langSelectorService;
    private readonly IActiveSourceSettings _activeSourceSettings;
    private readonly IPlaybackVolumeSettings _playbackVolumeSettings;
    private readonly ILastPlayedChannelSettings _lastPlayedChannelSettings;
    private readonly IPlaybackEngineService _playbackEngineService;
    private readonly ILogger<ActivationService> _logger;

    public ActivationService(
        ActivationHandler<LaunchActivatedEventArgs> defaultHandler,
        IEnumerable<IActivationHandler> activationHandlers,
        IDatabaseInitializer databaseInitializer,
        IThemeSettings themeSelectorService,
        ILanguageSettings langSelectorService,
        IActiveSourceSettings activeSourceSettings,
        IPlaybackVolumeSettings playbackVolumeSettings,
        ILastPlayedChannelSettings lastPlayedChannelSettings,
        IPlaybackEngineService playbackEngineService,
        ILogger<ActivationService> logger)
    {
        _defaultHandler = defaultHandler;
        _activationHandlers = activationHandlers;
        _databaseInitializer = databaseInitializer;
        _themeSelectorService = themeSelectorService;
        _langSelectorService = langSelectorService;
        _activeSourceSettings = activeSourceSettings;
        _playbackVolumeSettings = playbackVolumeSettings;
        _lastPlayedChannelSettings = lastPlayedChannelSettings;
        _playbackEngineService = playbackEngineService;
        _logger = logger;
    }

    public async Task ActivateAsync(object activationArgs)
    {
        // 1. Execute background initialization before UI activation.
        await Task.Run(InitializeAsync);

        // 2. Mount ShellPage as the window root content (hosting TitleBar + NavigationFrame).
        if (App.MainWindow.Content is not ShellPage)
        {
            App.MainWindow.Content = App.GetService<ShellPage>();
        }

        // 3. Apply requested theme & backdrop BEFORE activating MainWindow.
        await _themeSelectorService.SetRequestedThemeAsync();

        // 4. Handle any non-default activation handlers (e.g. protocol / file activation).
        await HandleActivationAsync(activationArgs);

        // 5. Execute post-activation tasks without blocking first-frame render.
        await StartupAsync();
    }

    private async Task HandleActivationAsync(object activationArgs)
    {
        var activationHandler = _activationHandlers.FirstOrDefault(h => h.CanHandle(activationArgs));

        if (activationHandler is not null)
        {
            await activationHandler.HandleAsync(activationArgs);
        }

        if (_defaultHandler.CanHandle(activationArgs))
        {
            await _defaultHandler.HandleAsync(activationArgs);
        }
    }

    private async Task InitializeAsync()
    {
        await _databaseInitializer.InitializeAsync().ConfigureAwait(false);
        await _themeSelectorService.InitializeAsync().ConfigureAwait(false);
        await _langSelectorService.InitializeAsync().ConfigureAwait(false);
        await _activeSourceSettings.InitializeAsync().ConfigureAwait(false);
        await _playbackVolumeSettings.InitializeAsync().ConfigureAwait(false);
        await _lastPlayedChannelSettings.InitializeAsync().ConfigureAwait(false);
        await _playbackEngineService.InitializeOptionsAsync().ConfigureAwait(false);
    }

    private async Task StartupAsync()
    {
        await _langSelectorService.SetRequestedLanguageAsync();
        _logger.LogInformation("Application started");
    }
}
