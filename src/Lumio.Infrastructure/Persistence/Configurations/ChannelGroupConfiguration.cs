// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lumio.Infrastructure.Persistence.Configurations;

public sealed class ChannelGroupConfiguration : EntityBaseConfiguration<ChannelGroup>
{
    public override void Configure(EntityTypeBuilder<ChannelGroup> builder)
    {
        base.Configure(builder);

        builder.ToTable("ChannelGroups");

        builder.Property(x => x.Key)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(x => x.Key);
    }
}
