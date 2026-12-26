using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Finds a link that still works, for every operation that receives one.</summary>
public sealed class LinkVerifier(IChallengeStore challenges, TimeProvider clock)
{
    /// <summary>
    /// Locks the link, so a second click waits and then finds it used. Call it inside a transaction, and
    /// call <see cref="AuthChallenge.Use"/> when the operation succeeds.
    /// </summary>
    public async Task<Result<AuthChallenge>> LockAsync(
        string token,
        ChallengePurpose[] purposes,
        CancellationToken cancellationToken)
    {
        var link = await challenges.LockAsync(OpaqueToken.Hash(token), cancellationToken);

        if (link is null || !purposes.Contains(link.Purpose))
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

        return link.IsExpired(clock.GetUtcNow()) ? AuthErrors.LinkExpired : link;
    }
}
