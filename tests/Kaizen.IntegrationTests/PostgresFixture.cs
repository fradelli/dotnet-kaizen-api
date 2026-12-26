using DotNet.Testcontainers.Builders;
using Kaizen.Infrastructure.Persistence;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Kaizen.IntegrationTests.PostgresFixture))]

namespace Kaizen.IntegrationTests;

/// <summary>
/// One disposable PostgreSQL for all the tests, prepared with the real setup file. Each test copies
/// its own database from a template that also has a table owned by another role, as Prisma has.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Image = "postgres:18.6-alpine";
    private const string Template = "kaizen_template";
    private const string MigratedTemplate = "kaizen_migrated";

    private readonly PostgreSqlContainer _server = new PostgreSqlBuilder(Image)
        .WithEnvironment("KAIZEN_AUTH_MIGRATION_PASSWORD", "migration-test")
        .WithEnvironment("KAIZEN_AUTH_RUNTIME_PASSWORD", "runtime-test")
        .WithResourceMapping(
            FilePath.Of(Path.Combine(AppContext.BaseDirectory, "setup-roles.sql")),
            FilePath.Of("/setup/setup-roles.sql"))
        .Build();

    public async ValueTask InitializeAsync()
    {
        await _server.StartAsync(TestContext.Current.CancellationToken);
        await ExecuteAsync("postgres", $"CREATE DATABASE {Template}");
        await RunSetupAsync(Template);
        await ExecuteAsync(
            Template,
            """
            CREATE ROLE prisma_owner;
            GRANT CREATE ON SCHEMA public TO prisma_owner;
            SET ROLE prisma_owner;
            CREATE TABLE public.workspace (id integer PRIMARY KEY);
            INSERT INTO public.workspace VALUES (1);
            """);

        await ExecuteAsync("postgres", $"CREATE DATABASE {MigratedTemplate} TEMPLATE {Template}");
        await using var factory = Connect(MigratedTemplate);
        await DatabaseMigrator.MigrateAsync(factory.Services, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync() => await _server.DisposeAsync();

    /// <summary>Runs the file that an administrator runs in each database.</summary>
    public async Task RunSetupAsync(string database)
    {
        var result = await _server.ExecAsync(
            ["psql", "-U", PostgreSqlBuilder.DefaultUsername, "-d", database, "-f", "/setup/setup-roles.sql"],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Stderr);
    }

    /// <summary>Returns the API on a database that has the roles and no migration.</summary>
    public Task<ApiFactory> CreateApiOnEmptyDatabaseAsync() => CopyAsync(Template);

    /// <summary>
    /// Returns the API on a database that has every migration. The API has not started, so a test can still
    /// change its settings.
    /// </summary>
    public Task<ApiFactory> CreateApiAsync() => CopyAsync(MigratedTemplate);

    private async Task<ApiFactory> CopyAsync(string template)
    {
        var name = $"test_{Guid.NewGuid():N}";
        await ExecuteAsync("postgres", $"CREATE DATABASE {name} TEMPLATE {template}");

        return Connect(name);
    }

    private ApiFactory Connect(string name)
    {
        var factory = new ApiFactory();
        factory.Settings["Database:ConnectionString"] = ConnectAs("kaizen_auth_runtime", "runtime-test", name);
        factory.Settings["Database:MigrationConnectionString"] =
            ConnectAs("kaizen_auth_migration", "migration-test", name);

        return factory;
    }

    private string ConnectAs(string username, string password, string database) =>
        new NpgsqlConnectionStringBuilder(_server.GetConnectionString())
        {
            Database = database,
            Username = username,
            Password = password,
        }.ConnectionString;

    private async Task ExecuteAsync(string database, string sql)
    {
        // No pool, because an open connection to the template would block its copy.
        var connection = new NpgsqlConnectionStringBuilder(_server.GetConnectionString())
        {
            Database = database,
            Pooling = false,
        };
        await using var server = NpgsqlDataSource.Create(connection);
        await using var command = server.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
