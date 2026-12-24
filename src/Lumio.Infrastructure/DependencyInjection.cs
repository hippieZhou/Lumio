// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Lumio.Application.Contracts.Persistence;
using Lumio.Application.Contracts.Services;
using Lumio.Infrastructure.Parsing;
using Lumio.Infrastructure.Persistence;
using Lumio.Infrastructure.Persistence.Interceptors;
using Lumio.Infrastructure.Services;

namespace Lumio.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string appRootPath,
        string databaseFileName = "data.db")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appRootPath);
        Directory.CreateDirectory(appRootPath);

        var databasePath = Path.Combine(appRootPath, databaseFileName);

        services.AddSingleton<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        services.AddSingleton<IDbConnectionInterceptor, SqliteJournalModeSettingInterceptor>();

        services.AddPooledDbContextFactory<AppDbContext>((sp, options) =>
        {
            var migrationsAssemblyName = typeof(AppDbContext).Assembly.GetName().Name;
            options.UseSqlite($"Data Source={databasePath}", db => db.MigrationsAssembly(migrationsAssemblyName));

            options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
            options.AddInterceptors(sp.GetServices<IDbConnectionInterceptor>());
        });

        services.AddSingleton<IAppDbContextFactory, AppDbContextFactory>();
        services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();
        services.AddSingleton<IFileService, FileService>();
        services.AddSingleton<IM3uParser, M3uParser>();
        services.AddSingleton<ISettingsRepository>(sp =>
            new JsonSettingsRepository(appRootPath, sp.GetRequiredService<ILogger<JsonSettingsRepository>>()));
        services.AddSingleton<IChannelLatencyService, ChannelLatencyService>();
        services.AddSingleton<IEpgService, XmltvEpgService>();

        return services;
    }
}
