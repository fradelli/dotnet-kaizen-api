using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <param name="Session">The new session, or null when the person must first open the link in the email.</param>
public sealed record GoogleSignIn(OpenedSession? Session);

/// <summary>
/// Decides what a Google identity may do. The subject finds the account. An equal email never attaches the
/// identity by itself: the mailbox receives a link first.
/// </summary>
public sealed class SignInWithGoogle(
    IAuthTransaction transaction,
    IAccountStore accounts,
    ISessionStore sessions,
    GoogleAccounts google,
    RequestLink requestLink)
{
    /// <param name="identity">The person, from a verified ID token.</param>
    /// <param name="language">The language of a possible email.</param>
    /// <param name="address">The network address of the person.</param>
    /// <param name="startedAt">When the API received the answer of Google.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public Task<Result<GoogleSignIn>> ExecuteAsync(
        GoogleIdentity identity,
        LinkLanguage language,
        string address,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken) =>
        transaction.RunAsync(
            () => SignInAsync(identity, language, address, startedAt, cancellationToken),
            cancellationToken);

    private async Task<Result<GoogleSignIn>> SignInAsync(
        GoogleIdentity identity,
        LinkLanguage language,
        string address,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        if (await FindKnownAsync(identity.Subject, cancellationToken) is { } known)
        {
            return await OpenAsync(known, startedAt, cancellationToken);
        }

        if (!identity.IsEmailVerified || EmailNormalizer.Normalize(identity.Email) is not { } email)
        {
            return AuthErrors.EmailNotVerified;
        }

        var account = await accounts.FindAsync(email, cancellationToken);

        if (account is null && identity.ProvesMailbox)
        {
            var registered = await google.FindOrCreateAsync(email, address, cancellationToken);

            if (!registered.IsSuccess)
            {
                return registered.Error;
            }

            account = registered.Value.Account;

            if (registered.Value.IsNew)
            {
                google.Attach(account, identity.Subject);

                return await OpenAsync(account, startedAt, cancellationToken);
            }

            // Another request created the account meanwhile, perhaps with this same identity.
            if (await FindKnownAsync(identity.Subject, cancellationToken) is { } created)
            {
                return await OpenAsync(created, startedAt, cancellationToken);
            }
        }

        if (account is not null
            && (await sessions.GetProvidersAsync(account.Id, cancellationToken)).Contains(IdentityProvider.Google))
        {
            return AuthErrors.IdentityConflict;
        }

        // The answer is the same with and without an account, because this person did not prove the mailbox.
        return await requestLink.ExecuteAsync(
            new LinkRequest(email, language, identity.Subject), address, cancellationToken) is { } error
            ? error
            : new GoogleSignIn(Session: null);
    }

    private Task<Account?> FindKnownAsync(string subject, CancellationToken cancellationToken) =>
        accounts.FindByIdentityAsync(IdentityProvider.Google, subject, cancellationToken);

    private async Task<Result<GoogleSignIn>> OpenAsync(
        Account account,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        var session = await google.OpenAsync(account, startedAt, cancellationToken);

        return session.IsSuccess ? new GoogleSignIn(session.Value) : session.Error;
    }
}
