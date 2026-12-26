using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Creates a link for an email that may sign in or sign up, and sends it.</summary>
public sealed class SendLink(
    IAuthTransaction transaction,
    IAccountStore accounts,
    IChallengeStore challenges,
    IOwnerGrantStore grants,
    ILinkSender sender,
    SignUpPolicy signUp,
    TimeProvider clock)
{
    public async Task ExecuteAsync(LinkRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await ChoosePurposeAsync(request, cancellationToken) is not { } purpose)
        {
            return;
        }

        var token = OpaqueToken.Create();
        await transaction.RunAsync(
            async () =>
            {
                var now = clock.GetUtcNow();
                await challenges.CancelAsync(request.Email, purpose, now, cancellationToken);
                challenges.Add(new AuthChallenge(
                    Guid.CreateVersion7(),
                    purpose,
                    request.Email,
                    request.GoogleSubject,
                    OpaqueToken.Hash(token),
                    now));

                return true;
            },
            cancellationToken);

        await sender.SendAsync(purpose, request.Email, token, request.Language, cancellationToken);
    }

    /// <summary>Returns null when the email may do nothing.</summary>
    private async Task<ChallengePurpose?> ChoosePurposeAsync(LinkRequest request, CancellationToken cancellationToken)
    {
        var isGoogle = request.GoogleSubject is not null;

        if (await accounts.FindAsync(request.Email, cancellationToken) is { } account)
        {
            return account.Status != AccountStatus.Active ? null
                : isGoogle ? ChallengePurpose.GoogleLink
                : ChallengePurpose.SignIn;
        }

        // The owner grant works only with Google.
        if (isGoogle)
        {
            return signUp.IsOpen || await grants.IsOpenAsync(request.Email, clock.GetUtcNow(), cancellationToken)
                ? ChallengePurpose.GoogleSignup
                : null;
        }

        return signUp.IsOpen ? ChallengePurpose.SignIn : null;
    }
}
