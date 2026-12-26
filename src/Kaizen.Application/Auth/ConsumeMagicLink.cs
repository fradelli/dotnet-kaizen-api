using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Turns a magic link into a session, and creates the account on the first sign-in.</summary>
public sealed class ConsumeMagicLink(
    IAuthTransaction transaction,
    IChallengeStore challenges,
    IRateLimiter limiter,
    AccountRegistrar registrar,
    SessionOpener opener,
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
            () => ConsumeAsync(OpaqueToken.Hash(token), address, startedAt, cancellationToken),
            cancellationToken);
    }

    private async Task<Result<OpenedSession>> ConsumeAsync(
        string tokenHash,
        string address,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        // The lock makes a second click wait, and then find the link used.
        var link = await challenges.LockAsync(tokenHash, cancellationToken);

        if (link is not { Purpose: ChallengePurpose.SignIn })
        {
            return AuthErrors.InvalidLink;
        }

        if (link.UsedAt is not null)
        {
            return AuthErrors.LinkAlreadyUsed;
        }

        if (link.CancelledAt is not null)
        {
            return AuthErrors.LinkReplaced;
        }

        if (link.IsExpired(clock.GetUtcNow()))
        {
            return AuthErrors.LinkExpired;
        }

        // A refused signup leaves the link unused, so the person can try again while it lasts.
        var account = await registrar.FindOrCreateAsync(link.Email, address, cancellationToken);

        if (!account.IsSuccess)
        {
            return account.Error;
        }

        link.Use(clock.GetUtcNow());

        return await opener.OpenAsync(account.Value.Id, SignInMethod.MagicLink, startedAt, cancellationToken);
    }
}
