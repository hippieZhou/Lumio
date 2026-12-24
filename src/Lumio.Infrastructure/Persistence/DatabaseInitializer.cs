// Copyright (c) hippieZhou. All rights reserved.

using Lumio.Application.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lumio.Infrastructure.Persistence;

/// <summary>
/// Initializes the SQLite database on startup (applies migrations or creates schema)
/// and performs lightweight housekeeping for legacy data.
/// </summary>
public sealed class DatabaseInitializer : IDatabaseInitializer
{
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

    public DatabaseInitializer(IDbContextFactory<AppDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var migrations = db.Database.GetMigrations();
        if (migrations.Any())
        {
            await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
        }

        await CleanupLegacyDataAsync(db, cancellationToken).ConfigureAwait(false);
    }

    private static async Task CleanupLegacyDataAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        // Remove any legacy orphaned sample channels not linked to a user subscription source.
        await db.Channels
            .IgnoreQueryFilters()
            .Where(c => c.SubscriptionSourceId == null)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // Remove any previously seeded built-in sample subscription sources.
        await db.SubscriptionSources
            .IgnoreQueryFilters()
            .Where(s => s.IsBuiltIn)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // Scrub any legacy local physical file paths from previously imported local sources.
        await db.SubscriptionSources
            .IgnoreQueryFilters()
            .Where(s => s.IsLocalFile && s.SourceUri != string.Empty)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(s => s.SourceUri, string.Empty),
                cancellationToken)
            .ConfigureAwait(false);
    }
}
