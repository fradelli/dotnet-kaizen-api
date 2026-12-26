using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>
/// Finds the account of a verified email, or creates it. Every sign-in method uses it, so they share the
/// signup switch and the limits. Call it inside a transaction.
/// </summary>
public sealed class AccountRegistrar(IAccountStore accounts, IRateLimiter limiter, SignUpPolicy signUp, TimeProvider clock)
{
    private const string Everyone = "everyone";

    /// <param name="email">An address that the person proved to own, in the form of <see cref="EmailNormalizer"/>.</param>
    /// <param name="address">The network address of the person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<Result<Account>> FindOrCreateAsync(
        string email,
        string address,
        CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(email, cancellationToken) is { } existing)
        {
            return existing;
        }

        if (!signUp.IsOpen)
        {
            return AuthErrors.SignUpClosed;
        }

        // The address comes first, so one address that insists does not use up the total.
        if ((await limiter.CountAsync(RateLimit.CreateAccountPerAddress, address, cancellationToken)
            ?? await limiter.CountAsync(RateLimit.CreateAccountInTotal, Everyone, cancellationToken)) is { } wait)
        {
            return AuthErrors.TooManyRequests(wait);
        }

        await accounts.TryCreateAsync(
            new Account(Guid.CreateVersion7(), email, clock.GetUtcNow()),
            cancellationToken);

        // Another request may have created it first. The unique email leaves only one.
        return (await accounts.FindAsync(email, cancellationToken))!;
    }
}
