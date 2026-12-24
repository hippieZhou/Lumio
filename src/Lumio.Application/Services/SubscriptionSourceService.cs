// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Application.Contracts.Persistence;
using Lumio.Application.Contracts.Services;
using Lumio.Application.Messages;
using Lumio.Application.Models;
using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lumio.Application.Services;

public sealed class SubscriptionSourceService : ISubscriptionSourceService
{
    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15),
    };

    private readonly IAppDbContextFactory _dbContextFactory;
    private readonly IPlaylistService _playlistService;
    private readonly IAppEventPublisher? _eventPublisher;

    public SubscriptionSourceService(
        IAppDbContextFactory dbContextFactory,
        IPlaylistService playlistService,
        IAppEventPublisher? eventPublisher = null)
    {
        _dbContextFactory = dbContextFactory;
        _playlistService = playlistService;
        _eventPublisher = eventPublisher;
    }

    public async Task<IReadOnlyList<SubscriptionSourceDto>> GetSourcesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entities = await db.SubscriptionSources
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return entities
            .OrderBy(s => s.SortOrder)
            .ThenByDescending(s => s.CreatedAt)
            .Select(ToDto)
            .ToList();
    }

    public async Task<SubscriptionSyncResultDto> ImportRemoteAsync(
        string? name,
        string url,
        CancellationToken cancellationToken = default)
    {
        var trimmedUrl = url?.Trim() ?? string.Empty;
        if (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return new SubscriptionSyncResultDto(false, 0, ErrorMessage: "请输入有效的 http:// 或 https:// M3U 订阅链接。");
        }

        var resolvedName = string.IsNullOrWhiteSpace(name) ? uri.Host : name.Trim();

        string content;
        try
        {
            content = await SharedHttpClient.GetStringAsync(uri, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return new SubscriptionSyncResultDto(false, 0, ErrorMessage: $"拉取订阅源失败：{ex.Message}");
        }

        return await PersistAndImportSourceAsync(
            resolvedName,
            sourceUri: trimmedUrl,
            rawContent: content,
            isLocalFile: false,
            nameof(ImportRemoteAsync),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<SubscriptionSyncResultDto> ImportLocalFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new SubscriptionSyncResultDto(false, 0, ErrorMessage: "所选的本地 M3U 文件不存在或无法访问。");
        }

        string content;
        try
        {
            content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return new SubscriptionSyncResultDto(false, 0, ErrorMessage: $"读取本地文件失败：{ex.Message}");
        }

        var fileName = Path.GetFileNameWithoutExtension(filePath);

        // Do not store physical file paths; persist raw M3U content directly in SQLite.
        return await PersistAndImportSourceAsync(
            fileName,
            sourceUri: string.Empty,
            rawContent: content,
            isLocalFile: true,
            nameof(ImportLocalFileAsync),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<SubscriptionSourceDto?> UpdateAsync(
        Guid sourceId,
        string name,
        string sourceUri,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entity = await db.SubscriptionSources
            .FirstOrDefaultAsync(s => s.Id == sourceId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            entity.Name = name.Trim();
        }

        if (!entity.IsLocalFile && !string.IsNullOrWhiteSpace(sourceUri))
        {
            entity.SourceUri = sourceUri.Trim();
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishDataChanged(nameof(UpdateAsync));
        return ToDto(entity);
    }

    public async Task<SubscriptionSyncResultDto> SyncAsync(
        Guid sourceId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entity = await db.SubscriptionSources
            .FirstOrDefaultAsync(s => s.Id == sourceId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
        {
            return new SubscriptionSyncResultDto(false, 0, ErrorMessage: "未找到指定的订阅源。");
        }

        var result = await SyncEntityAsync(entity, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return result;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishDataChanged(nameof(SyncAsync));
        return new SubscriptionSyncResultDto(true, result.ImportedChannelCount, ToDto(entity));
    }

    public async Task<SubscriptionBatchSyncResultDto> SyncAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entities = await db.SubscriptionSources
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var syncedSources = 0;
        var totalChannels = 0;

        foreach (var entity in entities)
        {
            var result = await SyncEntityAsync(entity, cancellationToken).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                syncedSources++;
                totalChannels += result.ImportedChannelCount;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishDataChanged(nameof(SyncAllAsync));

        return new SubscriptionBatchSyncResultDto(
            syncedSources,
            totalChannels,
            entities.Select(ToDto).ToList());
    }

    public async Task<bool> DeleteAsync(Guid sourceId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entity = await db.SubscriptionSources
            .FirstOrDefaultAsync(s => s.Id == sourceId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
        {
            return false;
        }

        // Remove all channels belonging to this subscription source.
        var associatedChannels = await db.Channels
            .Where(c => c.SubscriptionSourceId == sourceId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (associatedChannels.Count > 0)
        {
            db.Channels.RemoveRange(associatedChannels);
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishDataChanged(nameof(DeleteAsync));
        return true;
    }

    private async Task<SubscriptionSyncResultDto> PersistAndImportSourceAsync(
        string name,
        string sourceUri,
        string rawContent,
        bool isLocalFile,
        string eventName,
        CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        SubscriptionSource? entity;
        if (isLocalFile)
        {
            entity = await db.SubscriptionSources
                .FirstOrDefaultAsync(s => s.IsLocalFile && s.Name == name, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            entity = await db.SubscriptionSources
                .FirstOrDefaultAsync(s => !s.IsLocalFile && s.SourceUri == sourceUri, cancellationToken)
                .ConfigureAwait(false);
        }

        var isNew = entity is null;
        if (entity is null)
        {
            var minSortOrder = await db.SubscriptionSources
                .Select(s => (int?)s.SortOrder)
                .MinAsync(cancellationToken)
                .ConfigureAwait(false) ?? 1;

            entity = new SubscriptionSource
            {
                Id = Guid.NewGuid(),
                Name = name,
                SourceUri = isLocalFile ? string.Empty : sourceUri,
                RawContent = rawContent,
                IsLocalFile = isLocalFile,
                IsBuiltIn = false,
                ChannelCount = 0,
                LastSyncedAt = DateTimeOffset.UtcNow,
                SortOrder = minSortOrder - 1,
            };

            db.SubscriptionSources.Add(entity);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            entity.Name = name;
            entity.SourceUri = isLocalFile ? string.Empty : sourceUri;
            entity.RawContent = rawContent;
        }

        var importedCount = await _playlistService
            .ImportM3uAsync(rawContent, entity.Id, cancellationToken)
            .ConfigureAwait(false);

        if (importedCount <= 0)
        {
            if (isNew)
            {
                db.SubscriptionSources.Remove(entity);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return new SubscriptionSyncResultDto(false, 0, ErrorMessage: "目标内容不包含有效的 #EXTINF 频道条目，请检查 M3U 格式。");
        }

        entity.ChannelCount = importedCount;
        entity.LastSyncedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        PublishDataChanged(eventName);
        return new SubscriptionSyncResultDto(true, importedCount, ToDto(entity));
    }

    private async Task<SubscriptionSyncResultDto> SyncEntityAsync(
        SubscriptionSource entity,
        CancellationToken cancellationToken)
    {
        string content;
        try
        {
            if (entity.IsLocalFile)
            {
                if (string.IsNullOrWhiteSpace(entity.RawContent))
                {
                    return new SubscriptionSyncResultDto(false, 0, ErrorMessage: $"「{entity.Name}」未包含已保存的 M3U 内容，请重新导入。");
                }

                content = entity.RawContent;
            }
            else
            {
                if (!Uri.TryCreate(entity.SourceUri, UriKind.Absolute, out var uri))
                {
                    return new SubscriptionSyncResultDto(false, 0, ErrorMessage: $"无效的订阅链接：{entity.SourceUri}");
                }

                content = await SharedHttpClient.GetStringAsync(uri, cancellationToken).ConfigureAwait(false);
                entity.RawContent = content;
            }
        }
        catch (Exception ex)
        {
            return new SubscriptionSyncResultDto(false, 0, ErrorMessage: $"「{entity.Name}」同步失败：{ex.Message}");
        }

        var importedCount = await _playlistService
            .ImportM3uAsync(content, entity.Id, cancellationToken)
            .ConfigureAwait(false);

        entity.ChannelCount = importedCount;
        entity.LastSyncedAt = DateTimeOffset.UtcNow;
        return new SubscriptionSyncResultDto(true, importedCount, ToDto(entity));
    }

    private void PublishDataChanged(string source)
    {
        _eventPublisher?.Publish(new DataChangedMessage(source, DateTimeOffset.UtcNow));
    }

    private static SubscriptionSourceDto ToDto(SubscriptionSource entity) => new(
        entity.Id,
        entity.Name,
        entity.IsLocalFile ? string.Empty : entity.SourceUri,
        entity.IsLocalFile,
        entity.IsBuiltIn,
        entity.ChannelCount,
        entity.LastSyncedAt,
        entity.SortOrder);
}
