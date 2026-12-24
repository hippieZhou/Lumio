// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lumio.Infrastructure.Persistence.Configurations;

public sealed class ChannelConfiguration : EntityBaseConfiguration<Channel>
{
    public override void Configure(EntityTypeBuilder<Channel> builder)
    {
        base.Configure(builder);

        builder.ToTable("Channels");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(160);

        builder.Property(x => x.ShortCode)
            .HasMaxLength(12);

        builder.Property(x => x.BadgeColorHex)
            .HasMaxLength(16);

        builder.Property(x => x.LogoUrl)
            .HasMaxLength(512);

        builder.Property(x => x.StreamUrl)
            .IsRequired()
            .HasMaxLength(1024);

        builder.Property(x => x.BackupStreamsRaw)
            .HasMaxLength(4000);

        builder.Property(x => x.TvgId)
            .HasMaxLength(128);

        builder.Property(x => x.TvgName)
            .HasMaxLength(160);

        builder.Property(x => x.Resolution)
            .HasMaxLength(32);

        builder.HasOne(x => x.Group)
            .WithMany(g => g.Channels)
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.SubscriptionSource)
            .WithMany()
            .HasForeignKey(x => x.SubscriptionSourceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.SubscriptionSourceId);
    }
}
