using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kaizen.Infrastructure.Auth;

internal sealed class SessionStore(KaizenDbContext context) : ISessionStore
{
    // Not tracked: the lock methods would return these copies instead of the rows that they read under the lock.
    public async Task<(AuthSession Session, Account Account)?> FindAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        var found = await context.Set<AuthSession>().AsNoTracking()
            .Where(session => session.TokenHash == tokenHash)
            .Join(
                context.Set<Account>(),
                session => session.AccountId,
                account => account.Id,
                (session, account) => new { session, account })
            .SingleOrDefaultAsync(cancellationToken);

        return found is null ? null : (found.session, found.account);
    }

    public async Task<Account?> LockAccountAsync(Guid id, CancellationToken cancellationToken)
    {
        var accounts = await context.Set<Account>()
            .FromSql($"SELECT * FROM auth.account WHERE id = {id} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return accounts.SingleOrDefault();
    }

    public async Task<AuthSession?> LockSessionAsync(Guid id, CancellationToken cancellationToken)
    {
        var sessions = await context.Set<AuthSession>()
            .FromSql($"SELECT * FROM auth.auth_session WHERE id = {id} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return sessions.SingleOrDefault();
    }

    public async Task<IReadOnlyList<IdentityProvider>> GetProvidersAsync(
        Guid accountId,
        CancellationToken cancellationToken) =>
        await context.Set<AccountIdentity>()
            .Where(identity => identity.AccountId == accountId)
            .Select(identity => identity.Provider)
            .ToListAsync(cancellationToken);

    public Task RevokeAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken) =>
        RevokeAsync(
            context.Set<AuthSession>().Where(session => session.TokenHash == tokenHash),
            now,
            cancellationToken);

    public Task<int> RevokeAllAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken) =>
        RevokeAsync(
            context.Set<AuthSession>().Where(session => session.AccountId == accountId),
            now,
            cancellationToken);

    public void Add(AuthSession session) => context.Add(session);

    private static Task<int> RevokeAsync(
        IQueryable<AuthSession> sessions,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        sessions
            .Where(session => session.RevokedAt == null && session.ExpiresAt > now)
            .ExecuteUpdateAsync(update => update.SetProperty(session => session.RevokedAt, now), cancellationToken);
}
