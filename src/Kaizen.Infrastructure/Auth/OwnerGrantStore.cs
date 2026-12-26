using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kaizen.Infrastructure.Auth;

internal sealed class OwnerGrantStore(KaizenDbContext context) : IOwnerGrantStore
{
    public async Task<bool> TryGrantAsync(string email, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        // One statement, so two operators never create two owners.
        var rows = await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO auth.owner_grant AS existing (id, email, expires_at)
            VALUES ({OwnerGrant.OnlyId}, {email}, {expiresAt})
            ON CONFLICT (id) DO UPDATE SET email = excluded.email, expires_at = excluded.expires_at
            WHERE existing.account_id IS NULL
            """,
            cancellationToken);

        return rows == 1;
    }

    public Task<bool> IsOpenAsync(string email, DateTimeOffset now, CancellationToken cancellationToken) =>
        FindOpen(email, now).AnyAsync(cancellationToken);

    public Task UseAsync(string email, Guid accountId, DateTimeOffset now, CancellationToken cancellationToken) =>
        FindOpen(email, now).ExecuteUpdateAsync(
            update => update
                .SetProperty(grant => grant.AccountId, accountId)
                .SetProperty(grant => grant.Email, (string?)null),
            cancellationToken);

    public Task<Guid?> FindOwnerAsync(CancellationToken cancellationToken) =>
        context.Set<OwnerGrant>().Select(grant => grant.AccountId).SingleOrDefaultAsync(cancellationToken);

    private IQueryable<OwnerGrant> FindOpen(string email, DateTimeOffset now) =>
        context.Set<OwnerGrant>()
            .Where(grant => grant.Email == email && grant.AccountId == null && grant.ExpiresAt > now);
}
