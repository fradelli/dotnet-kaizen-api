using Kaizen.Application.Errors;

namespace Kaizen.Application.Auth;

public static class AuthErrors
{
    /// <summary>One answer for every cause, so it does not tell whether a token or an account exists.</summary>
    public static ApplicationError InvalidSession { get; } =
        new(ErrorKind.Unauthorized, "invalid_session", "Sign in to continue.");

    public static ApplicationError InvalidLink { get; } =
        new(ErrorKind.Unauthorized, "invalid_link", "The link is not valid.");

    public static ApplicationError LinkAlreadyUsed { get; } =
        new(ErrorKind.Conflict, "link_already_used", "The link has already been used.");

    public static ApplicationError LinkReplaced { get; } =
        new(ErrorKind.Conflict, "link_replaced", "A newer link replaced this one.");

    public static ApplicationError LinkExpired { get; } =
        new(ErrorKind.Gone, "link_expired", "The link has expired.");

    /// <summary>Only a person who proved the email receives it, so it tells nothing to anyone else.</summary>
    public static ApplicationError SignUpClosed { get; } =
        new(ErrorKind.Forbidden, "sign_up_closed", "New accounts are not open.");

    public static ApplicationError EmailNotVerified { get; } =
        new(ErrorKind.Forbidden, "email_not_verified", "Google did not verify the email.");

    /// <summary>The account has another Google identity, or the identity has another account.</summary>
    public static ApplicationError IdentityConflict { get; } =
        new(ErrorKind.Conflict, "external_identity_conflict", "The Google account cannot be used for this email.");

    public static ApplicationError OwnerExists { get; } =
        new(ErrorKind.Conflict, "owner_exists", "The owner already exists.");

    public static ApplicationError TooManyPendingRequests { get; } =
        new(ErrorKind.Unavailable, ErrorCodes.ServiceUnavailable, "The API cannot accept the request now.");

    public static ApplicationError AccountBlocked { get; } =
        new(ErrorKind.Forbidden, "account_blocked", "The account cannot sign in.");

    /// <summary>Every session of the account ended while this sign-in was running.</summary>
    public static ApplicationError SignInCancelled { get; } =
        new(ErrorKind.Conflict, "sign_in_cancelled", "Sign in again.");

    public static ApplicationError TooManyRequests(TimeSpan retryAfter) =>
        new(ErrorKind.RateLimited, ErrorCodes.RateLimited, "Too many requests.", retryAfter);
}
