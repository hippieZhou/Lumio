// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Application.Models;

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Manages IPTV subscription sources (CRUD, remote/local M3U import, and synchronization) persisted in SQLite.
/// </summary>
public interface ISubscriptionSourceService
{
    Task<IReadOnlyList<SubscriptionSourceDto>> GetSourcesAsync(CancellationToken cancellationToken = default);

    Task<SubscriptionSyncResultDto> ImportRemoteAsync(string? name, string url, CancellationToken cancellationToken = default);

    Task<SubscriptionSyncResultDto> ImportLocalFileAsync(string filePath, CancellationToken cancellationToken = default);

    Task<SubscriptionSourceDto?> UpdateAsync(Guid sourceId, string name, string sourceUri, CancellationToken cancellationToken = default);

    Task<SubscriptionSyncResultDto> SyncAsync(Guid sourceId, CancellationToken cancellationToken = default);

    Task<SubscriptionBatchSyncResultDto> SyncAllAsync(CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid sourceId, CancellationToken cancellationToken = default);
}
