using System.Security.Cryptography;
using System.Text;
using Kaizen.Application.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kaizen.Infrastructure.Auth;

/// <summary>Counts in PostgreSQL, so a restart or a second instance keeps the limits.</summary>
internal sealed class RateLimiter(KaizenDbContext context, IOptions<AuthOptions> options, TimeProvider clock)
    : IRateLimiter
{
    public async Task<TimeSpan?> CountAsync(RateLimit limit, string subject, CancellationToken cancellationToken)
    {
        var rule = options.Value.Limits.Get(limit);
        var operation = SnakeCaseEnumConverter<RateLimit>.ToText(limit);
        var subjectHash = Hash($"{operation}:{subject}");
        var now = clock.GetUtcNow();
        var windowEnd = now + rule.Window;

        // One statement, so requests at the same time never count the same number.
        var counters = await context.Database.SqlQuery<Counter>(
            $"""
            INSERT INTO auth.auth_rate_limit AS current (operation, subject_hash, count, expires_at)
            VALUES ({operation}, {subjectHash}, 1, {windowEnd})
            ON CONFLICT (operation, subject_hash) DO UPDATE SET
                count = CASE WHEN current.expires_at <= {now} THEN 1 ELSE current.count + 1 END,
                expires_at = CASE WHEN current.expires_at <= {now} THEN {windowEnd} ELSE current.expires_at END
            RETURNING count, expires_at
            """).ToListAsync(cancellationToken);
        var counter = counters.Single();

        return counter.Count > rule.Permits ? counter.ExpiresAt - now : null;
    }

    private string Hash(string text) => Convert.ToHexStringLower(HMACSHA256.HashData(
        Encoding.UTF8.GetBytes(options.Value.RateLimitSecret),
        Encoding.UTF8.GetBytes(text)));

    private sealed record Counter(int Count, DateTimeOffset ExpiresAt);
}
