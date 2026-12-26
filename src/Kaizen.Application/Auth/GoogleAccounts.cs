using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>
/// The steps that both Google operations share: create the account, attach the identity, and open the session.
/// Call it inside a transaction.
/// </summary>
public sealed class GoogleAccounts(
    IAccountStore accounts,
    IOwnerGrantStore grants,
    AccountRegistrar registrar,
    SessionOpener opener,
    TimeProvider clock)
{
    /// <summary>Finds or creates the account. The owner grant opens the signup for its email.</summary>
    public async Task<Result<RegisteredAccount>> FindOrCreateAsync(
        string email,
        string address,
        CancellationToken cancellationToken)
    {
        var isInvited = await grants.IsOpenAsync(email, clock.GetUtcNow(), cancellationToken);

        return await registrar.FindOrCreateAsync(email, address, isInvited, cancellationToken);
    }

    public void Attach(Account account, string subject)
    {
        ArgumentNullException.ThrowIfNull(account);

        accounts.Add(new AccountIdentity(
            Guid.CreateVersion7(),
            account.Id,
            IdentityProvider.Google,
            subject,
            clock.GetUtcNow()));
    }

    public async Task<Result<OpenedSession>> OpenAsync(
        Account account,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        var session = await opener.OpenAsync(account.Id, SignInMethod.Google, startedAt, cancellationToken);

        if (session.IsSuccess)
        {
            await grants.UseAsync(account.Email, account.Id, clock.GetUtcNow(), cancellationToken);
        }

        return session;
    }
}
