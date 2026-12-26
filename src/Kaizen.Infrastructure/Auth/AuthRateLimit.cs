namespace Kaizen.Infrastructure.Auth;

/// <summary>How many times one address or email used an operation in the current window.</summary>
internal sealed class AuthRateLimit
{
    public required string Operation { get; init; }

    /// <summary>A keyed hash, because an address and an email are personal data.</summary>
    public required string SubjectHash { get; init; }

    public int Count { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }
}
