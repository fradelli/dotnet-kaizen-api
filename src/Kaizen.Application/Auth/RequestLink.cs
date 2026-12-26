using Kaizen.Application.Errors;

namespace Kaizen.Application.Auth;

/// <summary>Accepts a request for any link. It counts every email alike and never looks for the account.</summary>
public sealed class RequestLink(IRateLimiter limiter, ILinkRequests requests)
{
    /// <summary>Returns null when it accepts the request.</summary>
    public async Task<ApplicationError?> ExecuteAsync(
        LinkRequest request,
        string address,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if ((await limiter.CountAsync(RateLimit.RequestLinkPerAddress, address, cancellationToken)
            ?? await limiter.CountAsync(RateLimit.RequestLinkPerEmail, request.Email, cancellationToken)) is { } wait)
        {
            return AuthErrors.TooManyRequests(wait);
        }

        return requests.TryAdd(request) ? null : AuthErrors.TooManyPendingRequests;
    }
}
