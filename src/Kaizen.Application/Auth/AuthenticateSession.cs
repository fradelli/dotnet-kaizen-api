using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>
/// Checks a session against the database on every request, so a revoked session stops at the next one.
/// At most once in 24 hours, the check also extends the idle limit.
/// </summary>
public sealed class AuthenticateSession(ISessionStore sessions, IAuthTransaction transaction, TimeProvider clock)
{
    public async Task<Result<CurrentSession>> ExecuteAsync(string token, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        if (await sessions.FindAsync(OpaqueToken.Hash(token), cancellationToken) is not var (session, account)
            || !IsValid(session, account, now))
        {
            return AuthErrors.InvalidSession;
        }

        return session.NeedsExtension(now)
            ? await transaction.RunAsync(() => ExtendAsync(session, now, cancellationToken), cancellationToken)
            : new CurrentSession(account, session.Id);
    }

    /// <summary>Another request may have ended or extended the session meanwhile, so it reads both rows again.</summary>
    private async Task<Result<CurrentSession>> ExtendAsync(
        AuthSession found,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var account = await sessions.LockAccountAsync(found.AccountId, cancellationToken);
        var session = await sessions.LockSessionAsync(found.Id, cancellationToken);

        if (account is null || session is null || !IsValid(session, account, now))
        {
            return AuthErrors.InvalidSession;
        }

        if (session.NeedsExtension(now))
        {
            session.Extend(now);
        }

        return new CurrentSession(account, session.Id);
    }

    private static bool IsValid(AuthSession session, Account account, DateTimeOffset now) =>
        session.IsActive(now) && account.Status == AccountStatus.Active;
}
