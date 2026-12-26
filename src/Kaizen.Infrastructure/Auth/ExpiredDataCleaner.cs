using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kaizen.Infrastructure.Auth;

/// <summary>
/// Deletes, every hour, the counters of past windows, an owner grant that nobody used, and the links that expired more than a day ago.
/// A link holds an email that may belong to nobody with an account, so it does not stay.
/// </summary>
internal sealed partial class ExpiredDataCleaner(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<ExpiredDataCleaner> logger) : BackgroundService
{
    /// <summary>For this time after the end, a link still answers why it does not work.</summary>
    public static readonly TimeSpan LinkRetention = TimeSpan.FromDays(1);

    private static readonly TimeSpan _interval = TimeSpan.FromHours(1);

    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<KaizenDbContext>();
        var now = clock.GetUtcNow();
        var lastLinkEnd = now - LinkRetention;

        await context.Set<AuthRateLimit>()
            .Where(counter => counter.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
        await context.Set<AuthChallenge>()
            .Where(challenge => challenge.ExpiresAt <= lastLinkEnd)
            .ExecuteDeleteAsync(cancellationToken);
        await context.Set<OwnerGrant>()
            .Where(grant => grant.AccountId == null && grant.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await CleanAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailure(exception.GetType().FullName);
            }
        }
    }

    [LoggerMessage(EventName = "cleaning_failed", Level = LogLevel.Error, Message = "Expired data was not deleted: {ExceptionType}")]
    private partial void LogFailure(string? exceptionType);
}
