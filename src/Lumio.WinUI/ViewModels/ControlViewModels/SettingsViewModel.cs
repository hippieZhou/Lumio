// Copyright (c) hippieZhou. All rights reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.WinUI;
using Lumio.Application.Contracts.Services;
using Lumio.Domain.Options;
using Lumio.WinUI.Contracts.Services.Notifications;
using Lumio.WinUI.Contracts.Services.Settings;
using Lumio.WinUI.Contracts.ViewModels;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Lumio.WinUI.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly IThemeSettings _themeSelectorSettings;
    private readonly ILanguageSettings _langSelectorSettings;
    private readonly IStartupSettings _startupSettings;
    private readonly ISubscriptionSourceService _subscriptionSourceService;
    private readonly IPlaybackEngineService _playbackEngineService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<SettingsViewModel> _logger;
    private bool _isInitialized;
    private string? _initialLanguageCode;

    public SettingsViewModel(
        IThemeSettings themeSelectorSettings,
        ILanguageSettings langSelectorSettings,
        IStartupSettings startupSettings,
        ISubscriptionSourceService subscriptionSourceService,
        IPlaybackEngineService playbackEngineService,
        INotificationService notificationService,
        ILogger<SettingsViewModel> logger)
    {
        _themeSelectorSettings = themeSelectorSettings;
        _langSelectorSettings = langSelectorSettings;
        _startupSettings = startupSettings;
        _subscriptionSourceService = subscriptionSourceService;
        _playbackEngineService = playbackEngineService;
        _notificationService = notificationService;
        _logger = logger;

        _playbackEngineService.RequiresEngineRestartChanged += OnRequiresEngineRestartChanged;
    }

    public ObservableCollection<SubscriptionSourceItem> SubscriptionSources { get; } = [];

    public ObservableCollection<LanguageItem> SupportedLanguages { get; } = [];

    [ObservableProperty]
    public partial string NewSourceName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewSourceUrl { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanOperateSources))]
    public partial bool IsSyncingAny { get; set; }

    public bool CanOperateSources => !IsSyncingAny;

    [ObservableProperty]
    public partial ElementTheme ElementTheme { get; set; }

    partial void OnElementThemeChanged(ElementTheme value)
    {
        if (!_isInitialized)
        {
            return;
        }

        _ = _themeSelectorSettings.SetThemeAsync(value);
    }

    [ObservableProperty]
    public partial bool RequiresAppRestart { get; set; }

    [ObservableProperty]
    public partial LanguageItem? ElementLanguage { get; set; }

    partial void OnElementLanguageChanged(LanguageItem? value)
    {
        if (!_isInitialized || value is null)
        {
            return;
        }

        _ = ChangeLanguageAsync(value);
    }

    [ObservableProperty]
    public partial bool StartupEnabled { get; set; }

    partial void OnStartupEnabledChanged(bool value)
    {
        if (!_isInitialized)
        {
            return;
        }

        _ = SetStartupAsync(value);
    }

    [ObservableProperty]
    public partial bool IsStartupConfigurable { get; set; } = true;

    [ObservableProperty]
    public partial string? StartupDescription { get; set; } = "Settings_StartupDescription_Default".GetLocalized();

    [ObservableProperty]
    public partial string? VersionDescription { get; set; }

    [ObservableProperty]
    public partial string? WinAppSdkRuntimeDetails { get; set; }

    [ObservableProperty]
    public partial string? LoggerPath { get; set; }

    // ------------------------------------------------------------------
    // LibVLC Playback & Enhancement Settings
    // ------------------------------------------------------------------

    [ObservableProperty]
    public partial bool RequiresEngineRestart { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReloadEngine))]
    public partial bool IsReloadingEngine { get; set; }

    public bool CanReloadEngine => !IsReloadingEngine;

    [ObservableProperty]
    public partial bool EnableHardwareDecoding { get; set; } = true;

    partial void OnEnableHardwareDecodingChanged(bool value) => PersistPlaybackEnhancementIfReady();

    [ObservableProperty]
    public partial int DeinterlaceModeIndex { get; set; } = (int)DeinterlaceModeOption.Auto;

    partial void OnDeinterlaceModeIndexChanged(int value) => PersistPlaybackEnhancementIfReady();

    [ObservableProperty]
    public partial bool EnableSharpen { get; set; }

    partial void OnEnableSharpenChanged(bool value) => PersistPlaybackEnhancementIfReady();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SharpenStrengthText))]
    public partial double SharpenStrength { get; set; } = PlaybackEnhancementOptions.DefaultSharpenStrength;

    partial void OnSharpenStrengthChanged(double value) => PersistPlaybackEnhancementIfReady();

    public string SharpenStrengthText => SharpenStrength.ToString("0.00", CultureInfo.InvariantCulture);

    [ObservableProperty]
    public partial int BufferPresetIndex { get; set; } = 1;

    partial void OnBufferPresetIndexChanged(int value) => PersistPlaybackEnhancementIfReady();

    [ObservableProperty]
    public partial bool EnableHttpReconnect { get; set; } = true;

    partial void OnEnableHttpReconnectChanged(bool value) => PersistPlaybackEnhancementIfReady();

    [ObservableProperty]
    public partial string CustomUserAgent { get; set; } = PlaybackEnhancementOptions.DefaultUserAgent;

    partial void OnCustomUserAgentChanged(string value) => PersistPlaybackEnhancementIfReady();

    [ObservableProperty]
    public partial bool EnableVolumeNormalization { get; set; }

    partial void OnEnableVolumeNormalizationChanged(bool value) => PersistPlaybackEnhancementIfReady();

    public void Uninitialize()
    {
        _playbackEngineService.RequiresEngineRestartChanged -= OnRequiresEngineRestartChanged;
    }

    [RelayCommand]
    private async Task Loaded()
    {
        _isInitialized = false;

        ElementTheme = _themeSelectorSettings.Theme;

        SupportedLanguages.Clear();
        foreach (var lang in _langSelectorSettings.Languages)
        {
            SupportedLanguages.Add(lang);
        }

        ElementLanguage = _langSelectorSettings.Language;
        _initialLanguageCode ??= ElementLanguage?.Code;
        RequiresAppRestart = !string.Equals(ElementLanguage?.Code, _initialLanguageCode, StringComparison.OrdinalIgnoreCase);
        VersionDescription = RuntimeHelper.GetVersionDescription();
        WinAppSdkRuntimeDetails = RuntimeHelper.WinAppSdkRuntimeDetails;
        LoggerPath = AppPaths.GetLogRootPath();

        var startupState = await _startupSettings.GetStateAsync();
        UpdateStartupState(startupState);

        ApplyPlaybackOptionsToProperties(_playbackEngineService.CurrentOptions);
        RequiresEngineRestart = _playbackEngineService.RequiresEngineRestart;

        await ReloadSubscriptionSourcesAsync();

        _isInitialized = true;
    }

    [RelayCommand]
    private async Task ReloadEngineAsync()
    {
        if (IsReloadingEngine)
        {
            return;
        }

        IsReloadingEngine = true;
        try
        {
            await _playbackEngineService.ReloadEngineAsync();
            RequiresEngineRestart = _playbackEngineService.RequiresEngineRestart;
            _notificationService.Success(
                "Settings_EngineReloaded_Title".GetLocalized(),
                "Settings_EngineReloaded_Message".GetLocalized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reload LibVLC engine from settings");
            _notificationService.Error("Settings_EngineReloadFailed_Title".GetLocalized(), ex.Message);
        }
        finally
        {
            IsReloadingEngine = false;
        }
    }

    [RelayCommand]
    private async Task ResetPlaybackOptionsAsync()
    {
        var defaults = PlaybackEnhancementOptions.Default;

        _isInitialized = false;
        ApplyPlaybackOptionsToProperties(defaults);
        _isInitialized = true;

        await _playbackEngineService.UpdateOptionsAsync(defaults);
        RequiresEngineRestart = _playbackEngineService.RequiresEngineRestart;
        _notificationService.Success(
            "Settings_ResetDefaults_Title".GetLocalized(),
            "Settings_ResetDefaults_Message".GetLocalized());
    }

    [RelayCommand]
    private async Task ImportRemoteSourceAsync()
    {
        IsSyncingAny = true;
        try
        {
            var result = await _subscriptionSourceService.ImportRemoteAsync(NewSourceName, NewSourceUrl);
            if (!result.IsSuccess || result.Source is null)
            {
                _notificationService.Warning("Settings_ImportFailed_Title".GetLocalized(), result.ErrorMessage ?? "Settings_ImportFailed_Title".GetLocalized());
                return;
            }

            await ReloadSubscriptionSourcesAsync();
            NewSourceName = string.Empty;
            NewSourceUrl = string.Empty;
            _notificationService.Success(
                "Settings_ImportSuccess_Title".GetLocalized(),
                string.Format(CultureInfo.CurrentCulture, "Settings_ImportSuccess_MessageFormat".GetLocalized(), result.Source.Name, result.ImportedChannelCount));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error importing remote M3U source");
            _notificationService.Error("Settings_ImportFailed_Title".GetLocalized(), ex.Message);
        }
        finally
        {
            IsSyncingAny = false;
        }
    }

    public async Task ImportLocalFileAsync(string filePath)
    {
        IsSyncingAny = true;
        try
        {
            var result = await _subscriptionSourceService.ImportLocalFileAsync(filePath);
            if (!result.IsSuccess || result.Source is null)
            {
                _notificationService.Warning("Settings_ImportFailed_Title".GetLocalized(), result.ErrorMessage ?? "Settings_ImportFailed_Title".GetLocalized());
                return;
            }

            await ReloadSubscriptionSourcesAsync();
            _notificationService.Success(
                "Settings_ImportSuccess_Title".GetLocalized(),
                string.Format(CultureInfo.CurrentCulture, "Settings_ImportSuccess_MessageFormat".GetLocalized(), result.Source.Name, result.ImportedChannelCount));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error importing local M3U file {FilePath}", filePath);
            _notificationService.Error("Settings_ImportFailed_Title".GetLocalized(), ex.Message);
        }
        finally
        {
            IsSyncingAny = false;
        }
    }

    [RelayCommand]
    private async Task SyncSourceAsync(SubscriptionSourceItem? source)
    {
        if (source is null || source.IsSyncing)
        {
            return;
        }

        source.IsSyncing = true;
        IsSyncingAny = true;
        try
        {
            var result = await _subscriptionSourceService.SyncAsync(source.Id);
            if (!result.IsSuccess || result.Source is null)
            {
                _notificationService.Error("Settings_SyncFailed_Title".GetLocalized(), result.ErrorMessage ?? "Settings_SyncFailed_Title".GetLocalized());
                return;
            }

            source.ApplyDto(result.Source);
            _notificationService.Success(
                "Settings_SyncSuccess_Title".GetLocalized(),
                string.Format(CultureInfo.CurrentCulture, "Settings_SyncSuccess_MessageFormat".GetLocalized(), result.Source.Name, result.ImportedChannelCount));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error syncing subscription source {Name}", source.Name);
            _notificationService.Error("Settings_SyncFailed_Title".GetLocalized(), ex.Message);
        }
        finally
        {
            source.IsSyncing = false;
            IsSyncingAny = SubscriptionSources.Any(s => s.IsSyncing);
        }
    }

    [RelayCommand]
    private async Task SyncAllSourcesAsync()
    {
        if (IsSyncingAny || SubscriptionSources.Count == 0)
        {
            return;
        }

        IsSyncingAny = true;
        foreach (var item in SubscriptionSources)
        {
            item.IsSyncing = true;
        }

        try
        {
            var result = await _subscriptionSourceService.SyncAllAsync();
            SubscriptionSources.Clear();
            foreach (var dto in result.Sources)
            {
                SubscriptionSources.Add(SubscriptionSourceItem.FromDto(dto));
            }

            if (result.SyncedSourceCount == 0)
            {
                _notificationService.Info(
                    "Settings_SyncAllNone_Title".GetLocalized(),
                    "Settings_SyncAllNone_Message".GetLocalized());
            }
            else
            {
                _notificationService.Success(
                    "Settings_SyncAllComplete_Title".GetLocalized(),
                    string.Format(CultureInfo.CurrentCulture, "Settings_SyncAllComplete_MessageFormat".GetLocalized(), result.SyncedSourceCount, result.TotalChannelCount));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error syncing all subscription sources");
            _notificationService.Error("Settings_SyncFailed_Title".GetLocalized(), ex.Message);
        }
        finally
        {
            foreach (var item in SubscriptionSources)
            {
                item.IsSyncing = false;
            }

            IsSyncingAny = false;
        }
    }

    [RelayCommand]
    private async Task DeleteSourceAsync(SubscriptionSourceItem? source)
    {
        if (source is null)
        {
            return;
        }

        var deleted = await _subscriptionSourceService.DeleteAsync(source.Id);
        if (deleted)
        {
            SubscriptionSources.Remove(source);
            _notificationService.Info(
                "Settings_DeleteSource_Title".GetLocalized(),
                string.Format(CultureInfo.CurrentCulture, "Settings_DeleteSource_MessageFormat".GetLocalized(), source.Name));
        }
    }

    private void PersistPlaybackEnhancementIfReady()
    {
        if (!_isInitialized)
        {
            return;
        }

        var updated = BuildCurrentPlaybackOptions();
        _ = SavePlaybackOptionsAsync(updated);
    }

    private async Task SavePlaybackOptionsAsync(PlaybackEnhancementOptions options)
    {
        try
        {
            await _playbackEngineService.UpdateOptionsAsync(options);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save playback enhancement options");
            _notificationService.Error("Settings_SaveFailed_Title".GetLocalized(), ex.Message);
        }
    }

    private PlaybackEnhancementOptions BuildCurrentPlaybackOptions() => new()
    {
        EnableHardwareDecoding = EnableHardwareDecoding,
        EnableVolumeNormalization = EnableVolumeNormalization,
        CustomUserAgent = string.IsNullOrWhiteSpace(CustomUserAgent)
            ? PlaybackEnhancementOptions.DefaultUserAgent
            : CustomUserAgent.Trim(),
        DeinterlaceMode = DeinterlaceModeIndex switch
        {
            0 => DeinterlaceModeOption.Off,
            2 => DeinterlaceModeOption.Yadif2x,
            _ => DeinterlaceModeOption.Auto,
        },
        EnableSharpen = EnableSharpen,
        SharpenStrength = Math.Clamp(
            Math.Round(SharpenStrength, 2),
            PlaybackEnhancementOptions.MinSharpenStrength,
            PlaybackEnhancementOptions.MaxSharpenStrength),
        BufferPreset = BufferPresetIndex switch
        {
            0 => NetworkBufferPreset.FastSwitch,
            2 => NetworkBufferPreset.AntiJitter,
            _ => NetworkBufferPreset.Balanced,
        },
        EnableHttpReconnect = EnableHttpReconnect,
    };

    private void ApplyPlaybackOptionsToProperties(PlaybackEnhancementOptions options)
    {
        EnableHardwareDecoding = options.EnableHardwareDecoding;
        EnableVolumeNormalization = options.EnableVolumeNormalization;
        CustomUserAgent = options.CustomUserAgent;
        DeinterlaceModeIndex = options.DeinterlaceMode switch
        {
            DeinterlaceModeOption.Off => 0,
            DeinterlaceModeOption.Yadif2x => 2,
            _ => 1,
        };
        EnableSharpen = options.EnableSharpen;
        SharpenStrength = Math.Clamp(
            options.SharpenStrength,
            PlaybackEnhancementOptions.MinSharpenStrength,
            PlaybackEnhancementOptions.MaxSharpenStrength);
        BufferPresetIndex = options.BufferPreset switch
        {
            NetworkBufferPreset.FastSwitch => 0,
            NetworkBufferPreset.AntiJitter => 2,
            _ => 1,
        };
        EnableHttpReconnect = options.EnableHttpReconnect;
    }

    private void OnRequiresEngineRestartChanged(object? sender, bool requiresRestart)
    {
        _ = UIHelper.ExecuteOnUIThreadAsync(() => RequiresEngineRestart = requiresRestart);
    }

    private async Task ReloadSubscriptionSourcesAsync()
    {
        var sources = await _subscriptionSourceService.GetSourcesAsync();
        SubscriptionSources.Clear();
        foreach (var dto in sources)
        {
            SubscriptionSources.Add(SubscriptionSourceItem.FromDto(dto));
        }
    }

    private async Task SetStartupAsync(bool enable)
    {
        var success = await _startupSettings.SetEnabledAsync(enable);
        var state = await _startupSettings.GetStateAsync();
        UpdateStartupState(state);

        if (!success && enable)
        {
            var message = state switch
            {
                StartupState.DisabledByUser => "Settings_StartupDisabled_UserMessage".GetLocalized(),
                StartupState.DisabledByPolicy => "Settings_StartupDisabled_PolicyMessage".GetLocalized(),
                _ => "Settings_StartupFailed_Message".GetLocalized(),
            };

            _notificationService.Warning("Settings_StartupDisabled_Title".GetLocalized(), message);
        }
    }

    private void UpdateStartupState(StartupState state)
    {
        StartupEnabled = state == StartupState.Enabled;
        IsStartupConfigurable = state is not (StartupState.DisabledByUser or StartupState.DisabledByPolicy);
        StartupDescription = state switch
        {
            StartupState.DisabledByUser => "Settings_StartupDescription_DisabledByUser".GetLocalized(),
            StartupState.DisabledByPolicy => "Settings_StartupDescription_DisabledByPolicy".GetLocalized(),
            _ => "Settings_StartupDescription_Default".GetLocalized(),
        };
    }

    private async Task ChangeLanguageAsync(LanguageItem lang)
    {
        await _langSelectorSettings.SetLanguageAsync(lang);
        RequiresAppRestart = !string.Equals(lang.Code, _initialLanguageCode, StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand]
    private static void RestartApp()
    {
        _ = AppInstance.Restart(string.Empty);
    }

    [RelayCommand]
    private async Task OpenlogsAsync()
    {
        try
        {
            var loggerPath = AppPaths.GetLogRootPath();
            await Launcher.LaunchFolderPathAsync(loggerPath);
        }
        catch (Exception ex)
        {
            _notificationService.Error("Common_Error_Title".GetLocalized(), "Settings_LogsOpenFailed_Message".GetLocalized());
            _logger.LogError(ex, ex.Message);
        }
    }

    [RelayCommand]
    private void CloneRepo(string link)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(link);
            Clipboard.SetContent(package);
            _notificationService.Success("Common_Success_Title".GetLocalized(), "Settings_RepositoryCopied_Message".GetLocalized());
        }
        catch (Exception ex)
        {
            _notificationService.Error("Common_Error_Title".GetLocalized(), "Settings_RepositoryCopyFailed_Message".GetLocalized());
            _logger.LogError(ex, "Failed to copy the repository link to clipboard. Exception: {ExceptionMessage}", ex.Message);
        }
    }

    [RelayCommand]
    private async Task BugRequest(string link)
    {
        try
        {
            await Launcher.LaunchUriAsync(new Uri(link));
        }
        catch (Exception ex)
        {
            _notificationService.Error("Common_Error_Title".GetLocalized(), "Settings_BugRequestOpenFailed_Message".GetLocalized());
            _logger.LogError(ex, "Failed to launch the bug request link. Exception: {ExceptionMessage}", ex.Message);
        }
    }
}
