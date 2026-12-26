namespace Kaizen.Application.Auth;

public interface IOwnerGrantStore
{
    /// <summary>Creates the grant or replaces an unused one. Returns false when the owner already exists.</summary>
    Task<bool> TryGrantAsync(string email, DateTimeOffset expiresAt, CancellationToken cancellationToken);

    Task<bool> IsOpenAsync(string email, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Makes the account the owner when an open grant has its email. Otherwise does nothing.</summary>
    Task UseAsync(string email, Guid accountId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Returns the account of the owner, or null before its first Google sign-in.</summary>
    Task<Guid?> FindOwnerAsync(CancellationToken cancellationToken);
}
