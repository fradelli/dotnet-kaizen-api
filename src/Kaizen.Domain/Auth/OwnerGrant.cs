namespace Kaizen.Domain.Auth;

/// <summary>
/// Lets one email create the account of the owner, even when signup is closed. The table has at most one row,
/// and it stays after the use, so a second owner is never granted.
/// </summary>
public sealed class OwnerGrant(Guid id, string? email, DateTimeOffset expiresAt)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    /// <summary>The ID of the only row.</summary>
    public static readonly Guid OnlyId = new("00000000-0000-7000-8000-000000000001");

    public Guid Id { get; private set; } = id;

    /// <summary>Empty after the use, because the account has it.</summary>
    public string? Email { get; private set; } = email;

    public DateTimeOffset ExpiresAt { get; private set; } = expiresAt;

    /// <summary>The account of the owner, after the first Google sign-in.</summary>
    public Guid? AccountId { get; private set; }
}
