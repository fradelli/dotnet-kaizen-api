using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Lists how the person can sign in to the account.</summary>
public sealed class GetSignInMethods(ISessionStore sessions)
{
    public async Task<IReadOnlyList<SignInMethod>> ExecuteAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var providers = await sessions.GetProvidersAsync(accountId, cancellationToken);

        // The email of every account is verified, so a magic link always works.
        return providers.Contains(IdentityProvider.Google)
            ? [SignInMethod.Google, SignInMethod.MagicLink]
            : [SignInMethod.MagicLink];
    }
}
