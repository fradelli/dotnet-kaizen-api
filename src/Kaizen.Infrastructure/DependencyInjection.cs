using Kaizen.Application.Auth;
using Kaizen.Application.Health;
using Kaizen.Infrastructure.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Kaizen.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>();
        services.AddOptions<DatabaseMigrationOptions>().BindConfiguration(DatabaseOptions.SectionName);
        services.AddSingleton<IValidateOptions<DatabaseMigrationOptions>, DatabaseMigrationOptionsValidator>();
        services.AddSingleton(provider => CreateDataSource(
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddSingleton<IReadinessProbe, DatabaseReadinessProbe>();
        services.AddDbContext<KaizenDbContext>((provider, options) =>
            Configure(options, provider.GetRequiredService<NpgsqlDataSource>()));

        return services.AddAuth();
    }

    private static IServiceCollection AddAuth(this IServiceCollection services)
    {
        services.AddOptions<AuthOptions>().BindConfiguration(AuthOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAuthTransaction, AuthTransaction>();
        services.AddScoped<ISessionStore, SessionStore>();
        services.AddScoped<AuthenticateSession>();
        services.AddScoped<GetSignInMethods>();
        services.AddScoped<SessionOpener>();
        services.AddScoped<SignOut>();

        return services;
    }

    internal static void Configure(DbContextOptionsBuilder options, NpgsqlDataSource dataSource) =>
        options
            .UseNpgsql(dataSource, npgsql => npgsql
                .MigrationsHistoryTable(KaizenDbContext.HistoryTable, KaizenDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            // These events log the exception message, which can carry personal data. The API logs its type.
            .ConfigureWarnings(warnings => warnings.Ignore(
                CoreEventId.QueryIterationFailed,
                CoreEventId.SaveChangesFailed,
                RelationalEventId.CommandError,
                RelationalEventId.ConnectionError));

    internal static NpgsqlDataSource CreateDataSource(string connectionString)
    {
        var connection = new NpgsqlConnectionStringBuilder(connectionString)
        {
            // The container has no Kerberos library, and looking for it writes plain text among the JSON logs.
            GssEncryptionMode = GssEncryptionMode.Disable,
        };

        return NpgsqlDataSource.Create(connection);
    }
}
