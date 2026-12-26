namespace Kaizen.Domain.Auth;

/// <summary>An emailed link that proves the mailbox once. Only the hash of its token is stored.</summary>
public sealed class AuthChallenge(
    Guid id,
    ChallengePurpose purpose,
    string email,
    string? subject,
    string tokenHash,
    DateTimeOffset createdAt)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public Guid Id { get; private set; } = id;

    public ChallengePurpose Purpose { get; private set; } = purpose;

    public string Email { get; private set; } = email;

    /// <summary>The Google identity that waits for this proof. A sign-in link has none.</summary>
    public string? Subject { get; private set; } = subject;

    public string TokenHash { get; private set; } = tokenHash;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    public DateTimeOffset ExpiresAt { get; private set; } = createdAt + Lifetime;

    public DateTimeOffset? UsedAt { get; private set; }

    /// <summary>When a newer link of the same purpose replaced this one.</summary>
    public DateTimeOffset? CancelledAt { get; private set; }

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public void Use(DateTimeOffset now) => UsedAt = now;
}
