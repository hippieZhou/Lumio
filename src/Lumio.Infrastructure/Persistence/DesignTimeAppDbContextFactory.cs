// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Lumio.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for <c>dotnet ef</c> migrations (not used at runtime).
/// From the solution folder:
/// dotnet ef migrations add InitialCreate -p Lumio.Infrastructure -s Lumio.Infrastructure -o Persistence/Migrations
/// dotnet ef database update -p Lumio.Infrastructure -s Lumio.Infrastructure
/// </summary>
public sealed class DesignTimeAppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseSqlite("Data Source=Lumio.design.db");
        return new AppDbContext(optionsBuilder.Options);
    }
}
