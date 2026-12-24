// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Domain.Entities;

/// <summary>
/// Base entity for all persisted domain models.
/// Uses UTC timestamps and a soft-delete tombstone (<see cref="IsDeleted"/>) to support
/// local-first incremental sync across devices.
/// </summary>
public abstract class EntityBase
{
    public Guid Id { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }
}
