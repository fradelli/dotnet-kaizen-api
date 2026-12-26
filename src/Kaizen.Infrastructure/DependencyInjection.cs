using Kaizen.Application.Auth;
using Kaizen.Application.Health;
using Kaizen.Infrastructure.Auth;
using Kaizen.Infrastructure.Email;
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
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        services.AddSingleton(provider =>
            new SignUpPolicy(provider.GetRequiredService<IOptions<AuthOptions>>().Value.SignUpEnabled));
        services.AddSingleton<ILinkSender, SmtpLinkSender>();
        services.AddSingleton<LinkWorker>();
        services.AddSingleton<ILinkRequests>(provider => provider.GetRequiredService<LinkWorker>());
        services.AddHostedService(provider => provider.GetRequiredService<LinkWorker>());
        services.AddSingleton<ExpiredDataCleaner>();
        services.AddHostedService(provider => provider.GetRequiredService<ExpiredDataCleaner>());
        services.AddScoped<IAccountStore, AccountStore>();
        services.AddScoped<IAuthTransaction, AuthTransaction>();
        services.AddScoped<IChallengeStore, ChallengeStore>();
        services.AddScoped<IOwnerGrantStore, OwnerGrantStore>();
        services.AddScoped<IRateLimiter, RateLimiter>();
        services.AddScoped<ISessionStore, SessionStore>();
        services.AddScoped<AccountRegistrar>();
        services.AddScoped<AuthenticateSession>();
        services.AddScoped<ConfirmGoogle>();
        services.AddScoped<ConsumeMagicLink>();
        services.AddScoped<GetSignInMethods>();
        services.AddScoped<GoogleAccounts>();
        services.AddScoped<GrantOwner>();
        services.AddScoped<LinkVerifier>();
        services.AddScoped<RequestLink>();
        services.AddScoped<SendLink>();
        services.AddScoped<SessionOpener>();
        services.AddScoped<SignInWithGoogle>();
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
