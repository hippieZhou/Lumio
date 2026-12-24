// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lumio.Infrastructure.Persistence.Configurations;

public sealed class PlaybackHistoryConfiguration : EntityBaseConfiguration<PlaybackHistory>
{
    public override void Configure(EntityTypeBuilder<PlaybackHistory> builder)
    {
        base.Configure(builder);

        builder.ToTable("PlaybackHistories");

        builder.Property(x => x.ChannelName)
            .IsRequired()
            .HasMaxLength(160);

        builder.Property(x => x.LineName)
            .HasMaxLength(64);

        builder.HasIndex(x => x.WatchedAt);
    }
}
