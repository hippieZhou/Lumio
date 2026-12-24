// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Lumio.Domain.Entities;

namespace Lumio.Infrastructure.Persistence.Configurations;

/// <summary>
/// Shared EF Core entity configuration applying primary key, UTC audit indexes,
/// and global soft-delete filtering (<see cref="EntityBase.IsDeleted"/>).
/// </summary>
public abstract class EntityBaseConfiguration<TEntity> : IEntityTypeConfiguration<TEntity>
    where TEntity : EntityBase
{
    public virtual void Configure(EntityTypeBuilder<TEntity> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .IsRequired();

        builder.Property(e => e.UpdatedAt)
            .IsRequired();

        builder.Property(e => e.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasIndex(e => e.CreatedAt);
        builder.HasIndex(e => e.UpdatedAt);
        builder.HasIndex(e => e.IsDeleted);

        // Global soft-delete filter so tombstones remain hidden from standard queries.
        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}
