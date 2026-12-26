using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

public interface IChallengeStore
{
    /// <summary>Reads a link and stops every change of it until the end of the transaction.</summary>
    Task<AuthChallenge?> LockAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Cancels the unused links of the email with the same purpose.</summary>
    Task CancelAsync(string email, ChallengePurpose purpose, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(AuthChallenge challenge);
}
