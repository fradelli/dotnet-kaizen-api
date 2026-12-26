using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Kaizen.Infrastructure.Persistence;

/// <summary>
/// Brings the <c>auth</c> schema to the current version, with the migration role.
/// A deploy step runs it; the API never does at startup.
/// </summary>
public static class DatabaseMigrator
{
    public const string Command = "migrate";

    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        var connectionString = services.GetRequiredService<IOptions<DatabaseMigrationOptions>>()
            .Value.MigrationConnectionString;
        await using var dataSource = DependencyInjection.CreateDataSource(connectionString);
        var options = new DbContextOptionsBuilder<KaizenDbContext>();
        DependencyInjection.Configure(options, dataSource);
        await using var context = new KaizenDbContext(options.Options);

        await context.Database.MigrateAsync(cancellationToken);
    }
}
