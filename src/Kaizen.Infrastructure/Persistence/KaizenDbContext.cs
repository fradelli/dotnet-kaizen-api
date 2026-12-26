using Microsoft.EntityFrameworkCore;

namespace Kaizen.Infrastructure.Persistence;

/// <summary>Maps only the <c>auth</c> schema. Prisma owns <c>public</c>.</summary>
internal sealed class KaizenDbContext(DbContextOptions<KaizenDbContext> options) : DbContext(options)
{
    public const string Schema = "auth";
    public const string HistoryTable = "__ef_migrations_history";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KaizenDbContext).Assembly);
    }
}
