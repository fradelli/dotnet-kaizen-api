using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Finishes a Google sign-in whose mailbox needed a proof, with the link of the email.</summary>
public sealed class ConfirmGoogle(
    IAuthTransaction transaction,
    IRateLimiter limiter,
    LinkVerifier verifier,
    IAccountStore accounts,
    ISessionStore sessions,
    GoogleAccounts google,
    TimeProvider clock)
{
    public async Task<Result<OpenedSession>> ExecuteAsync(
        string token,
        string address,
        CancellationToken cancellationToken)
    {
        if (await limiter.CountAsync(RateLimit.ConsumeLinkPerAddress, address, cancellationToken) is { } wait)
        {
            return AuthErrors.TooManyRequests(wait);
        }

        var startedAt = clock.GetUtcNow();

        return await transaction.RunAsync(
            () => ConfirmAsync(token, address, startedAt, cancellationToken),
            cancellationToken);
    }

    private async Task<Result<OpenedSession>> ConfirmAsync(
        string token,
        string address,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        var verified = await verifier.LockAsync(
            token,
            [ChallengePurpose.GoogleSignup, ChallengePurpose.GoogleLink],
            cancellationToken);

        if (!verified.IsSuccess)
        {
            return verified.Error;
        }

        var link = verified.Value;
        var subject = link.Subject!;

        // The identity may have found an account after the email left.
        if (await accounts.FindByIdentityAsync(IdentityProvider.Google, subject, cancellationToken) is not null)
        {
            return AuthErrors.IdentityConflict;
        }

        var account = link.Purpose == ChallengePurpose.GoogleSignup
            ? await CreateAsync(link.Email, address, cancellationToken)
            : await FindFreeAsync(link.Email, cancellationToken);

        if (!account.IsSuccess)
        {
            return account.Error;
        }

        google.Attach(account.Value, subject);
        link.Use(clock.GetUtcNow());

        return await google.OpenAsync(account.Value, startedAt, cancellationToken);
    }

    private async Task<Result<Account>> CreateAsync(string email, string address, CancellationToken cancellationToken)
    {
        var registered = await google.FindOrCreateAsync(email, address, cancellationToken);

        if (!registered.IsSuccess)
        {
            return registered.Error;
        }

        // The email spoke of a new account. Attaching to an existing one needs the email that says so.
        return registered.Value.IsNew ? registered.Value.Account : AuthErrors.SignInCancelled;
    }

    private async Task<Result<Account>> FindFreeAsync(string email, CancellationToken cancellationToken)
    {
        // The lock makes a second identity wait, and then find the first one attached.
        if (await accounts.FindAsync(email, cancellationToken) is not { } found
            || await sessions.LockAccountAsync(found.Id, cancellationToken) is not { } account)
        {
            return AuthErrors.SignInCancelled;
        }

        if (account.Status != AccountStatus.Active)
        {
            return AuthErrors.AccountBlocked;
        }

        return (await sessions.GetProvidersAsync(account.Id, cancellationToken)).Contains(IdentityProvider.Google)
            ? AuthErrors.IdentityConflict
            : account;
    }
}
