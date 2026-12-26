using Kaizen.Application.Errors;

namespace Kaizen.Application.Auth;

/// <summary>Accepts a request for a link. It counts every email alike and never looks for the account.</summary>
public sealed class RequestMagicLink(IRateLimiter limiter, IMagicLinkRequests requests)
{
    /// <summary>Returns null when it accepts the request.</summary>
    public async Task<ApplicationError?> ExecuteAsync(string email, string address, CancellationToken cancellationToken)
    {
        if ((await limiter.CountAsync(RateLimit.RequestLinkPerAddress, address, cancellationToken)
            ?? await limiter.CountAsync(RateLimit.RequestLinkPerEmail, email, cancellationToken)) is { } wait)
        {
            return AuthErrors.TooManyRequests(wait);
        }

        return requests.TryAdd(email) ? null : AuthErrors.TooManyPendingRequests;
    }
}
