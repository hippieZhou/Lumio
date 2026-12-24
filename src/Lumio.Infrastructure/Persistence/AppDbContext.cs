// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Lumio.Application.Contracts.Persistence;
using Lumio.Domain.Entities;

namespace Lumio.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext, IAppDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<ChannelGroup> ChannelGroups => Set<ChannelGroup>();

    public DbSet<Channel> Channels => Set<Channel>();

    public DbSet<PlaybackHistory> PlaybackHistories => Set<PlaybackHistory>();

    public DbSet<EpgProgram> EpgPrograms => Set<EpgProgram>();

    public DbSet<SubscriptionSource> SubscriptionSources => Set<SubscriptionSource>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
