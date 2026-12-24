// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using System.Runtime.Versioning;
using Windows.ApplicationModel;
using Lumio.WinUI.Contracts.Services.Settings;
using Lumio.WinUI.Helpers;

namespace Lumio.WinUI.Services.Settings;

[SupportedOSPlatform("windows")]
public class StartupSettings : IStartupSettings
{
    private const string StartupTaskId = "LumioStartupTask";
    private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RegistryValueName = "Lumio";

    private readonly ILogger<StartupSettings> _logger;

    public StartupSettings(ILogger<StartupSettings> logger)
    {
        _logger = logger;
    }

    public async Task<StartupState> GetStateAsync()
    {
        if (RuntimeHelper.IsPackaged)
        {
            try
            {
                var startupTask = await StartupTask.GetAsync(StartupTaskId);
                return startupTask.State switch
                {
                    StartupTaskState.Enabled => StartupState.Enabled,
                    StartupTaskState.DisabledByUser => StartupState.DisabledByUser,
                    StartupTaskState.DisabledByPolicy => StartupState.DisabledByPolicy,
                    _ => StartupState.Disabled,
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve StartupTask state in MSIX mode.");
                return StartupState.Disabled;
            }
        }
        else
        {
            return GetRegistryStartupState();
        }
    }

    public async Task<bool> IsEnabledAsync()
    {
        var state = await GetStateAsync();
        return state == StartupState.Enabled;
    }

    public async Task<bool> SetEnabledAsync(bool enable)
    {
        if (RuntimeHelper.IsPackaged)
        {
            try
            {
                var startupTask = await StartupTask.GetAsync(StartupTaskId);
                if (enable)
                {
                    var state = await startupTask.RequestEnableAsync();
                    return state == StartupTaskState.Enabled;
                }
                else
                {
                    startupTask.Disable();
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to update StartupTask state in MSIX mode. Target enable: {Enable}", enable);
                return false;
            }
        }
        else
        {
            return SetRegistryStartup(enable);
        }
    }

    private StartupState GetRegistryStartupState()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: false);
            var value = key?.GetValue(RegistryValueName);
            return value is not null ? StartupState.Enabled : StartupState.Disabled;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to read startup registry key.");
            return StartupState.Disabled;
        }
    }

    private bool SetRegistryStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: true);
            if (key is null)
            {
                _logger.LogWarning("Startup registry key could not be opened with write access.");
                return false;
            }

            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    _logger.LogWarning("Unable to resolve process path for startup registry entry.");
                    return false;
                }

                key.SetValue(RegistryValueName, $"\"{exePath}\"");
                return true;
            }
            else
            {
                key.DeleteValue(RegistryValueName, throwOnMissingValue: false);
                return true;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update startup registry key. Target enable: {Enable}", enable);
            return false;
        }
    }
}

