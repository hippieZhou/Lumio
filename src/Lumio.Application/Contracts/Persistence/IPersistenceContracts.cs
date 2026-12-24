// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Lumio.Domain.Entities;

namespace Lumio.Application.Contracts.Persistence;

public interface IAppDbContext : IAsyncDisposable, IDisposable
{
    DbSet<ChannelGroup> ChannelGroups { get; }

    DbSet<Channel> Channels { get; }

    DbSet<PlaybackHistory> PlaybackHistories { get; }

    DbSet<EpgProgram> EpgPrograms { get; }

    DbSet<SubscriptionSource> SubscriptionSources { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
