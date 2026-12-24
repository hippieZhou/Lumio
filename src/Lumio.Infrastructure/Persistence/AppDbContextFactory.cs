// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Lumio.Application.Contracts.Persistence;

namespace Lumio.Infrastructure.Persistence;

public sealed class AppDbContextFactory : IAppDbContextFactory
{
    private readonly IDbContextFactory<AppDbContext> _innerFactory;

    public AppDbContextFactory(IDbContextFactory<AppDbContext> innerFactory)
    {
        _innerFactory = innerFactory;
    }

    public async Task<IAppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        return await _innerFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
    }
}
