using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kaizen.Infrastructure.Auth;

internal sealed class ChallengeStore(KaizenDbContext context) : IChallengeStore
{
    public async Task<AuthChallenge?> LockAsync(string tokenHash, CancellationToken cancellationToken)
    {
        var challenges = await context.Set<AuthChallenge>()
            .FromSql($"SELECT * FROM auth.auth_challenge WHERE token_hash = {tokenHash} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return challenges.SingleOrDefault();
    }

    public Task CancelAsync(
        string email,
        ChallengePurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        context.Set<AuthChallenge>()
            .Where(challenge => challenge.Email == email
                && challenge.Purpose == purpose
                && challenge.UsedAt == null
                && challenge.CancelledAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(challenge => challenge.CancelledAt, now), cancellationToken);

    public void Add(AuthChallenge challenge) => context.Add(challenge);
}
