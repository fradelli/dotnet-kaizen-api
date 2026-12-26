using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Creates a sign-in link for an email that may sign in or sign up, and sends it.</summary>
public sealed class SendMagicLink(
    IAuthTransaction transaction,
    IAccountStore accounts,
    IChallengeStore challenges,
    ILinkSender sender,
    SignUpPolicy signUp,
    TimeProvider clock)
{
    public async Task ExecuteAsync(string email, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(email, cancellationToken);
        var maySignIn = account is null ? signUp.IsOpen : account.Status == AccountStatus.Active;

        if (!maySignIn)
        {
            return;
        }

        var token = OpaqueToken.Create();
        await transaction.RunAsync(
            async () =>
            {
                var now = clock.GetUtcNow();
                await challenges.CancelAsync(email, ChallengePurpose.SignIn, now, cancellationToken);
                challenges.Add(new AuthChallenge(
                    Guid.CreateVersion7(),
                    ChallengePurpose.SignIn,
                    email,
                    OpaqueToken.Hash(token),
                    now));

                return true;
            },
            cancellationToken);

        await sender.SendAsync(ChallengePurpose.SignIn, email, token, cancellationToken);
    }
}
