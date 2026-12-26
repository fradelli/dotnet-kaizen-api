namespace Kaizen.Application.Auth;

public sealed class SignOut(ISessionStore sessions, IAuthTransaction transaction, TimeProvider clock)
{
    /// <summary>Ends the session of the token. It does nothing when the session already ended.</summary>
    public Task ExecuteAsync(string token, CancellationToken cancellationToken) =>
        sessions.RevokeAsync(OpaqueToken.Hash(token), clock.GetUtcNow(), cancellationToken);

    /// <summary>
    /// Ends every session of the account, and cancels the sign-ins that are running.
    /// Returns how many sessions ended.
    /// </summary>
    public Task<int> ExecuteForAllAsync(Guid accountId, CancellationToken cancellationToken) =>
        transaction.RunAsync(
            async () =>
            {
                var account = await sessions.LockAccountAsync(accountId, cancellationToken);
                var now = clock.GetUtcNow();
                account?.RevokeSessions(now);

                return await sessions.RevokeAllAsync(accountId, now, cancellationToken);
            },
            cancellationToken);
}
