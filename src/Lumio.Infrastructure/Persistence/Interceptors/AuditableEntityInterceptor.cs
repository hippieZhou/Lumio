// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Lumio.Domain.Entities;

namespace Lumio.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Automatically assigns <see cref="EntityBase.Id"/> (UUIDv7), <see cref="EntityBase.CreatedAt"/>,
/// and <see cref="EntityBase.UpdatedAt"/> in UTC on insert/update.
/// </summary>
public sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    public static void ApplyAuditDefaults(ChangeTracker changeTracker)
    {
        var now = TimeProvider.System.GetUtcNow();

        foreach (var entry in changeTracker.Entries<EntityBase>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.Id == Guid.Empty)
                {
                    entry.Entity.Id = Guid.CreateVersion7();
                }

                if (entry.Entity.CreatedAt == default)
                {
                    entry.Entity.CreatedAt = now;
                }

                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            ApplyAuditDefaults(eventData.Context.ChangeTracker);
        }

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            ApplyAuditDefaults(eventData.Context.ChangeTracker);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
