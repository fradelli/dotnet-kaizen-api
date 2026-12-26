using Kaizen.Application.Errors;

namespace Kaizen.Application.Auth;

public static class AuthErrors
{
    /// <summary>One answer for every cause, so it does not tell whether a token or an account exists.</summary>
    public static ApplicationError InvalidSession { get; } =
        new(ErrorKind.Unauthorized, "invalid_session", "Sign in to continue.");

    public static ApplicationError AccountBlocked { get; } =
        new(ErrorKind.Forbidden, "account_blocked", "The account cannot sign in.");

    /// <summary>Every session of the account ended while this sign-in was running.</summary>
    public static ApplicationError SignInCancelled { get; } =
        new(ErrorKind.Conflict, "sign_in_cancelled", "Sign in again.");
}
