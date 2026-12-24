// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lumio.Infrastructure.Persistence.Configurations;

public sealed class EpgProgramConfiguration : EntityBaseConfiguration<EpgProgram>
{
    public override void Configure(EntityTypeBuilder<EpgProgram> builder)
    {
        base.Configure(builder);

        builder.ToTable("EpgPrograms");

        builder.Property(x => x.ChannelTvgId)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(x => x.ChannelName)
            .IsRequired()
            .HasMaxLength(160);

        builder.Property(x => x.Title)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.Description)
            .HasMaxLength(1000);

        builder.HasIndex(x => new { x.ChannelTvgId, x.StartTime });
    }
}
