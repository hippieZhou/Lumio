// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lumio.Infrastructure.Persistence.Configurations;

public sealed class SubscriptionSourceConfiguration : EntityBaseConfiguration<SubscriptionSource>
{
    public override void Configure(EntityTypeBuilder<SubscriptionSource> builder)
    {
        base.Configure(builder);

        builder.ToTable("SubscriptionSources");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(160);

        builder.Property(x => x.SourceUri)
            .HasMaxLength(2048);

        builder.Property(x => x.RawContent);

        builder.HasIndex(x => x.SortOrder);
    }
}
