// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Models;

/// <summary>
/// Read model representing a persisted IPTV subscription source.
/// </summary>
public sealed record SubscriptionSourceDto(
    Guid Id,
    string Name,
    string SourceUri,
    bool IsLocalFile,
    bool IsBuiltIn,
    int ChannelCount,
    DateTimeOffset? LastSyncedAt,
    int SortOrder);

/// <summary>
/// Result of importing or synchronizing a single subscription source.
/// </summary>
public sealed record SubscriptionSyncResultDto(
    bool IsSuccess,
    int ImportedChannelCount,
    SubscriptionSourceDto? Source = null,
    string? ErrorMessage = null);

/// <summary>
/// Result of synchronizing all persisted subscription sources.
/// </summary>
public sealed record SubscriptionBatchSyncResultDto(
    int SyncedSourceCount,
    int TotalChannelCount,
    IReadOnlyList<SubscriptionSourceDto> Sources);
