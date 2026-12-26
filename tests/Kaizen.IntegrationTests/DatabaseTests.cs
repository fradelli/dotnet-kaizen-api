using System.Net;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kaizen.IntegrationTests;

public sealed class DatabaseTests(PostgresFixture postgres)
{
    private const string ListTables =
        """
        SELECT string_agg(schemaname || '.' || tablename, ',' ORDER BY schemaname, tablename)
        FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema')
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Starting_the_api_applies_no_migration()
    {
        await using var factory = await postgres.CreateApiOnEmptyDatabaseAsync();
        using var client = factory.CreateClient();
        using var ready = await client.GetAsync("/health/ready", Cancellation);

        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal("public.workspace", await RunAsync(factory, "ConnectionString", ListTables));
    }

    [Fact]
    public async Task Migrations_build_the_current_model_only_in_auth_and_can_run_again()
    {
        await using var factory = await postgres.CreateApiAsync();
        await DatabaseMigrator.MigrateAsync(factory.Services, Cancellation);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<KaizenDbContext>().Database;

        Assert.False(database.HasPendingModelChanges());
        Assert.Empty(await database.GetPendingMigrationsAsync(Cancellation));
        Assert.Equal(
            "auth.__ef_migrations_history,auth.account,auth.account_identity,auth.auth_challenge,auth.auth_rate_limit,auth.auth_session,public.workspace",
            await RunAsync(factory, "ConnectionString", ListTables));
    }

    [Theory]
    [InlineData("INSERT INTO public.workspace VALUES (2)")]
    [InlineData("UPDATE public.workspace SET id = 2")]
    [InlineData("DELETE FROM public.workspace")]
    [InlineData("TRUNCATE public.workspace")]
    [InlineData("ALTER TABLE public.workspace ADD COLUMN extra integer")]
    [InlineData("DROP TABLE public.workspace")]
    [InlineData("CREATE TABLE public.extra (id integer)")]
    public async Task Neither_api_role_can_change_what_prisma_owns(string sql)
    {
        await using var factory = await postgres.CreateApiAsync();

        await AssertDeniedAsync(factory, "ConnectionString", sql);
        await AssertDeniedAsync(factory, "MigrationConnectionString", sql);
    }

    [Fact]
    public async Task Runtime_role_reads_and_writes_rows_and_changes_no_table()
    {
        await using var factory = await postgres.CreateApiAsync();
        await RunAsync(factory, "MigrationConnectionString", "CREATE TABLE auth.sample (id integer)");

        await RunAsync(factory, "ConnectionString", "INSERT INTO auth.sample VALUES (1)");
        await RunAsync(factory, "ConnectionString", "UPDATE auth.sample SET id = 2");
        Assert.Equal(2, await RunAsync(factory, "ConnectionString", "SELECT id FROM auth.sample"));
        await RunAsync(factory, "ConnectionString", "DELETE FROM auth.sample");

        await AssertDeniedAsync(factory, "ConnectionString", "DROP TABLE auth.sample");
        await AssertDeniedAsync(factory, "ConnectionString", "CREATE TABLE auth.extra (id integer)");
        await AssertDeniedAsync(factory, "ConnectionString", "DELETE FROM auth.__ef_migrations_history");
    }

    [Fact]
    public async Task Setup_file_can_run_again_after_the_migrations()
    {
        await using var factory = await postgres.CreateApiAsync();
        var name = new NpgsqlConnectionStringBuilder(factory.Settings["Database:ConnectionString"]).Database!;

        await postgres.RunSetupAsync(name);

        await AssertDeniedAsync(factory, "ConnectionString", "DELETE FROM auth.__ef_migrations_history");
    }

    private static async Task AssertDeniedAsync(ApiFactory factory, string setting, string sql)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(() => RunAsync(factory, setting, sql));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
    }

    private static async Task<object?> RunAsync(ApiFactory factory, string setting, string sql)
    {
        await using var source = NpgsqlDataSource.Create(factory.Settings[$"Database:{setting}"]);
        await using var command = source.CreateCommand(sql);

        return await command.ExecuteScalarAsync(Cancellation);
    }
}
