using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Turns a magic link into a session, and creates the account on the first sign-in.</summary>
public sealed class ConsumeMagicLink(
    IAuthTransaction transaction,
    IRateLimiter limiter,
    LinkVerifier verifier,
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
            () => ConsumeAsync(token, address, startedAt, cancellationToken),
            cancellationToken);
    }

    private async Task<Result<OpenedSession>> ConsumeAsync(
        string token,
        string address,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        var link = await verifier.LockAsync(token, [ChallengePurpose.SignIn], cancellationToken);

        if (!link.IsSuccess)
        {
            return link.Error;
        }

        // A refused signup leaves the link unused, so the person can try again while it lasts.
        var registered = await registrar.FindOrCreateAsync(
            link.Value.Email,
            address,
            isInvited: false,
            cancellationToken);

        if (!registered.IsSuccess)
        {
            return registered.Error;
        }

        link.Value.Use(clock.GetUtcNow());

        return await opener.OpenAsync(
            registered.Value.Account.Id,
            SignInMethod.MagicLink,
            startedAt,
            cancellationToken);
    }
}
