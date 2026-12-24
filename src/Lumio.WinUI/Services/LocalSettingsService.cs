// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.Extensions.Options;
using System.Text.Json;
using Windows.Storage;
using Lumio.Application.Contracts.Services;
using Lumio.Domain.Helpers;
using Lumio.WinUI.Contracts.Services;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Lumio.WinUI.Options;

namespace Lumio.WinUI.Services;

/// <summary>
/// Hybrid local settings service supporting WinRT native primitive types, Guid strings,
/// and automatic <see cref="System.Text.Json"/> serialization for complex objects/collections.
/// </summary>
public sealed class LocalSettingsService : ILocalSettingsService
{
    private const string DefaultLocalSettingsFile = "LocalSettings.json";
    private const string JsonPrefix = "__json__:";

    private readonly IFileService _fileService;
    private readonly string _applicationDataFolder;
    private readonly string _localSettingsFile;
    private readonly SemaphoreSlim _initLock = new(1, 1);

    private IDictionary<string, object?> _settings = new Dictionary<string, object?>();
    private bool _isInitialized;

    public LocalSettingsService(IFileService fileService, IOptions<LocalSettingsOptions> options)
    {
        _fileService = fileService;
        _applicationDataFolder = AppPaths.GetLocalFolderPath();
        _localSettingsFile = options.Value.LocalSettingsFile ?? DefaultLocalSettingsFile;
    }

    /// <summary>
    /// Synchronously reads a raw string setting before DI / <c>InitializeComponent()</c> is ready
    /// (e.g., to pre-apply <c>Application.RequestedTheme</c> in <c>App()</c>).
    /// </summary>
    public static string? TryReadRawStringSync(string key, string fileName = DefaultLocalSettingsFile)
    {
        try
        {
            if (RuntimeHelper.IsPackaged)
            {
                if (ApplicationData.Current.LocalSettings.Values.TryGetValue(key, out var obj))
                {
                    return UnwrapString(obj);
                }

                return null;
            }

            var path = Path.Combine(AppPaths.GetLocalFolderPath(), fileName);
            if (!File.Exists(path))
            {
                return null;
            }

            var content = File.ReadAllText(path);
            var dict = Json.Deserialize<Dictionary<string, JsonElement>>(content);
            if (dict is not null && dict.TryGetValue(key, out var element))
            {
                if (element.ValueKind == JsonValueKind.String)
                {
                    return UnwrapString(element.GetString());
                }

                return element.ToString();
            }
        }
        catch
        {
            // Swallow errors during early startup pre-load; fallback to default theme.
        }

        return null;
    }

    public async Task<T?> ReadSettingAsync<T>(string key)
    {
        if (RuntimeHelper.IsPackaged)
        {
            if (ApplicationData.Current.LocalSettings.Values.TryGetValue(key, out var obj))
            {
                return await DeserializeValueAsync<T>(obj).ConfigureAwait(false);
            }

            return default;
        }

        await InitializeAsync().ConfigureAwait(false);

        if (_settings.TryGetValue(key, out var raw))
        {
            return await DeserializeValueAsync<T>(raw).ConfigureAwait(false);
        }

        return default;
    }

    public async Task SaveSettingAsync<T>(string key, T value)
    {
        var storable = await SerializeValueAsync(value).ConfigureAwait(false);

        if (RuntimeHelper.IsPackaged)
        {
            if (storable is null)
            {
                ApplicationData.Current.LocalSettings.Values.Remove(key);
            }
            else
            {
                ApplicationData.Current.LocalSettings.Values[key] = storable;
            }

            return;
        }

        await InitializeAsync().ConfigureAwait(false);
        _settings[key] = storable;
        await _fileService.SaveAsync(_applicationDataFolder, _localSettingsFile, _settings).ConfigureAwait(false);
    }

    private async Task InitializeAsync()
    {
        if (_isInitialized)
        {
            return;
        }

        await _initLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!_isInitialized)
            {
                _settings = await _fileService.ReadAsync<IDictionary<string, object?>>(_applicationDataFolder, _localSettingsFile).ConfigureAwait(false)
                    ?? new Dictionary<string, object?>();
                _isInitialized = true;
            }
        }
        finally
        {
            _initLock.Release();
        }
    }

    private static bool IsWinRtNativePrimitive(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying == typeof(bool)
            || underlying == typeof(byte)
            || underlying == typeof(short)
            || underlying == typeof(ushort)
            || underlying == typeof(int)
            || underlying == typeof(uint)
            || underlying == typeof(long)
            || underlying == typeof(ulong)
            || underlying == typeof(float)
            || underlying == typeof(double)
            || underlying == typeof(char)
            || underlying == typeof(string)
            || underlying == typeof(DateTimeOffset)
            || underlying == typeof(TimeSpan);
    }

    private static async Task<object?> SerializeValueAsync<T>(T value)
    {
        if (value is null)
        {
            return null;
        }

        var type = typeof(T);
        var underlying = Nullable.GetUnderlyingType(type) ?? type;

        if (underlying == typeof(Guid))
        {
            return value.ToString();
        }

        if (underlying.IsEnum)
        {
            return value.ToString();
        }

        if (IsWinRtNativePrimitive(underlying))
        {
            return value;
        }

        return JsonPrefix + await Json.StringifyAsync(value).ConfigureAwait(false);
    }

    private static async Task<T?> DeserializeValueAsync<T>(object? raw)
    {
        if (raw is null)
        {
            return default;
        }

        var targetType = typeof(T);
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (raw is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                raw = element.GetString();
            }
            else
            {
                return element.Deserialize<T>();
            }
        }

        if (raw is T directValue)
        {
            if (directValue is string strVal && strVal.StartsWith(JsonPrefix, StringComparison.Ordinal))
            {
                return await Json.ToObjectAsync<T>(strVal[JsonPrefix.Length..]).ConfigureAwait(false);
            }

            return directValue;
        }

        if (raw is string text)
        {
            if (text.StartsWith(JsonPrefix, StringComparison.Ordinal))
            {
                return await Json.ToObjectAsync<T>(text[JsonPrefix.Length..]).ConfigureAwait(false);
            }

            if (underlying == typeof(Guid) && Guid.TryParse(text, out var guid))
            {
                return (T)(object)guid;
            }

            if (underlying.IsEnum && Enum.TryParse(underlying, text, ignoreCase: true, out var enumVal))
            {
                return (T)enumVal;
            }

            // Backward compatibility with previously JSON-stringified values (e.g., "\"Dark\"" or "true")
            try
            {
                return await Json.ToObjectAsync<T>(text).ConfigureAwait(false);
            }
            catch
            {
                if (underlying == typeof(string))
                {
                    return (T)(object)text;
                }
            }
        }

        return default;
    }

    private static string? UnwrapString(object? obj)
    {
        if (obj is not string text)
        {
            return obj?.ToString();
        }

        if (text.StartsWith(JsonPrefix, StringComparison.Ordinal))
        {
            text = text[JsonPrefix.Length..];
        }

        // Strip legacy JSON quotes if stored via Json.StringifyAsync("Dark") -> "\"Dark\""
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
        {
            return Json.Deserialize<string>(text);
        }

        return text;
    }
}
