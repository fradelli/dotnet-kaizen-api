namespace Kaizen.Domain.Auth;

/// <summary>One person, whatever the sign-in method. The ID never changes.</summary>
public sealed class Account(Guid id, string email, DateTimeOffset createdAt)
{
    public Guid Id { get; private set; } = id;

    /// <summary>A verified address, in the form of <see cref="EmailNormalizer"/>.</summary>
    public string Email { get; private set; } = email;

    public AccountStatus Status { get; private set; } = AccountStatus.Active;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    /// <summary>When every session last ended. A sign-in that started before it opens no session.</summary>
    public DateTimeOffset? SessionsRevokedAt { get; private set; }

    public bool AcceptsSignInStartedAt(DateTimeOffset startedAt) =>
        SessionsRevokedAt is not { } revokedAt || startedAt > revokedAt;

    public void RevokeSessions(DateTimeOffset now) => SessionsRevokedAt = now;
}
