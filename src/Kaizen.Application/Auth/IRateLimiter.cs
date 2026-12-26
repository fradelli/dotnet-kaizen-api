namespace Kaizen.Application.Auth;

/// <summary>An operation with its own counter. The configuration gives the size and the window of each one.</summary>
public enum RateLimit
{
    RequestLinkPerAddress,
    RequestLinkPerEmail,
    ConsumeLinkPerAddress,
    StartGooglePerAddress,
    CreateAccountPerAddress,
    CreateAccountInTotal,
}

public interface IRateLimiter
{
    /// <summary>Counts one use, also inside a transaction. Returns how long to wait when the limit is over.</summary>
    /// <param name="limit">The operation.</param>
    /// <param name="subject">The address or the email that is counted. It is stored only as a keyed hash.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<TimeSpan?> CountAsync(RateLimit limit, string subject, CancellationToken cancellationToken);
}
