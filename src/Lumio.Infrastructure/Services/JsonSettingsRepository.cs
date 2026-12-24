// Copyright (c) hippieZhou. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using Lumio.Application.Contracts.Services;
using Lumio.Domain.Options;
using Microsoft.Extensions.Logging;

namespace Lumio.Infrastructure.Services;

/// <summary>
/// JSON-backed implementation of <see cref="ISettingsRepository"/> with thread-safe atomic writes.
/// </summary>
public sealed class JsonSettingsRepository : ISettingsRepository, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _settingsFilePath;
    private readonly ILogger<JsonSettingsRepository> _logger;
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    public JsonSettingsRepository(string appRootPath, ILogger<JsonSettingsRepository> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appRootPath);
        Directory.CreateDirectory(appRootPath);

        _settingsFilePath = Path.Combine(appRootPath, "playback-enhancement.json");
        _logger = logger;
    }

    public async Task<PlaybackEnhancementOptions> LoadPlaybackEnhancementAsync(CancellationToken cancellationToken = default)
    {
        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return PlaybackEnhancementOptions.Default;
            }

            await using var stream = File.OpenRead(_settingsFilePath);
            var loaded = await JsonSerializer
                .DeserializeAsync<PlaybackEnhancementOptions>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            return loaded ?? PlaybackEnhancementOptions.Default;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read playback enhancement settings from {Path}; falling back to defaults.", _settingsFilePath);
            return PlaybackEnhancementOptions.Default;
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task SavePlaybackEnhancementAsync(
        PlaybackEnhancementOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var tempPath = $"{_settingsFilePath}.tmp";
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer
                    .SerializeAsync(stream, options, SerializerOptions, cancellationToken)
                    .ConfigureAwait(false);
            }

            File.Move(tempPath, _settingsFilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist playback enhancement settings to {Path}.", _settingsFilePath);
            throw;
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public void Dispose()
    {
        _ioLock.Dispose();
    }
}
