// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Windows.Globalization;
using System.Globalization;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Contracts.Services.Settings;

namespace Lumio.WinUI.Services.Settings;

/// <summary>
/// Manages application display languages following Windows App SDK / WinUI 3 official localization patterns.
/// </summary>
public class LanguageSettings : ILanguageSettings
{
    private const string SettingsKey = "AppLanguage";
    private readonly ILocalSettingsService _localSettingsService;
    private readonly ILogger<LanguageSettings> _logger;

    public IReadOnlyList<LanguageItem> Languages { get; } = new List<LanguageItem>
    {
        new("en-US", "English"),
        new("zh-Hans", "中文"),
    };

    public LanguageItem Language { get; private set; }

    public LanguageSettings(ILocalSettingsService localSettingsService, ILogger<LanguageSettings> logger)
    {
        _localSettingsService = localSettingsService;
        _logger = logger;
        Language = Languages[0];
    }

    public async Task InitializeAsync()
    {
        Language = await LoadLanguageFromSettingsAsync();
        await SetRequestedLanguageAsync();
    }

    public async Task SetLanguageAsync(LanguageItem lang)
    {
        Language = lang;
        await SetRequestedLanguageAsync();
        await SaveLanguageInSettingsAsync(Language);
    }

    public Task SetRequestedLanguageAsync()
    {
        var code = Language.Code;
        if (Windows.Globalization.Language.IsWellFormed(code))
        {
            // WinUI 3 official recommendation: configure PrimaryLanguageOverride with a valid BCP-47 tag.
            // In packaged apps this setting is persisted by the Windows runtime; in unpackaged apps it applies to the current process.
            ApplicationLanguages.PrimaryLanguageOverride = code;
        }
        else
        {
            _logger.LogError("Invalid language code: {Code}", code);
        }

        return Task.CompletedTask;
    }

    private async Task SaveLanguageInSettingsAsync(LanguageItem lang)
    {
        await _localSettingsService.SaveSettingAsync(SettingsKey, lang);
    }

    private async Task<LanguageItem> LoadLanguageFromSettingsAsync()
    {
        // 1. Check local settings (persisted user preference)
        var cachedLang = await _localSettingsService.ReadSettingAsync<LanguageItem>(SettingsKey);
        if (cachedLang is not null)
        {
            var matched = FindMatchingLanguage(cachedLang.Code);
            if (matched is not null)
            {
                return matched;
            }
        }

        // 2. Check ApplicationLanguages.PrimaryLanguageOverride (restored by Windows in packaged mode)
        var currentOverride = ApplicationLanguages.PrimaryLanguageOverride;
        if (!string.IsNullOrWhiteSpace(currentOverride))
        {
            var matched = FindMatchingLanguage(currentOverride);
            if (matched is not null)
            {
                return matched;
            }
        }

        // 3. Official WinUI 3 pattern: When no override is configured (system default),
        // ApplicationLanguages.Languages contains the prioritized languages resolved by MRT Core
        // based on the user's system preferences and the app's available resources.
        try
        {
            foreach (var runtimeLang in ApplicationLanguages.Languages)
            {
                var matched = FindMatchingLanguage(runtimeLang);
                if (matched is not null)
                {
                    return matched;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to inspect ApplicationLanguages.Languages.");
        }

        // 4. Fallback to default
        _logger.LogWarning("No matching language found in preferences. Defaulting to {DefaultLanguage}.", Languages[0].DisplayName);
        return Languages[0];
    }

    private LanguageItem? FindMatchingLanguage(string? languageTag)
    {
        if (string.IsNullOrWhiteSpace(languageTag))
        {
            return null;
        }

        // 1. Exact BCP-47 tag match (case-insensitive)
        var exact = Languages.FirstOrDefault(l => string.Equals(l.Code, languageTag, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        // 2. Script / Prefix match (e.g. "zh-Hans-CN" matches "zh-Hans", "zh-Hans" matches "zh-Hans-CN")
        var prefix = Languages.FirstOrDefault(l =>
            languageTag.StartsWith(l.Code + "-", StringComparison.OrdinalIgnoreCase) ||
            l.Code.StartsWith(languageTag + "-", StringComparison.OrdinalIgnoreCase));
        if (prefix is not null)
        {
            return prefix;
        }

        // 3. CultureInfo hierarchy match (e.g. "zh-CN" -> Parent "zh-Hans")
        try
        {
            var culture = CultureInfo.GetCultureInfo(languageTag);
            while (culture is not null && !string.IsNullOrEmpty(culture.Name))
            {
                var match = Languages.FirstOrDefault(l =>
                    string.Equals(l.Code, culture.Name, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    return match;
                }
                culture = culture.Parent;
            }

            // 4. Two-letter ISO language name match (e.g. "en-GB" matches "en-US")
            var targetTwoLetter = CultureInfo.GetCultureInfo(languageTag).TwoLetterISOLanguageName;
            return Languages.FirstOrDefault(l =>
            {
                try
                {
                    return string.Equals(CultureInfo.GetCultureInfo(l.Code).TwoLetterISOLanguageName, targetTwoLetter, StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    return false;
                }
            });
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
