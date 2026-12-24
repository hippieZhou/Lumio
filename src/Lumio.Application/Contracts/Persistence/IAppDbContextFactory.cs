// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Contracts.Persistence;

public interface IAppDbContextFactory
{
    Task<IAppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default);
}
