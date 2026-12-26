using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>
/// Opens the same kind of session for every sign-in method. Call it inside a transaction, after the
/// method proved who the person is and the account is saved.
/// </summary>
public sealed class SessionOpener(ISessionStore sessions, TimeProvider clock)
{
    /// <param name="accountId">The account that the method identified.</param>
    /// <param name="method">How the person signed in.</param>
    /// <param name="startedAt">
    /// When the API started to check the proof. Ending every session after this moment also cancels the sign-in.
    /// </param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<Result<OpenedSession>> OpenAsync(
        Guid accountId,
        SignInMethod method,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        if (await sessions.LockAccountAsync(accountId, cancellationToken) is not { Status: AccountStatus.Active } account)
        {
            return AuthErrors.AccountBlocked;
        }

        if (!account.AcceptsSignInStartedAt(startedAt))
        {
            return AuthErrors.SignInCancelled;
        }

        var token = OpaqueToken.Create();
        var session = new AuthSession(
            Guid.CreateVersion7(),
            account.Id,
            OpaqueToken.Hash(token),
            method,
            clock.GetUtcNow());
        sessions.Add(session);

        return new OpenedSession(account.Id, session.Id, token);
    }
}
