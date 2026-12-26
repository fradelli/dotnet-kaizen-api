using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

public interface ISessionStore
{
    /// <summary>Finds a session and its account, without a lock and without keeping them for a write.</summary>
    Task<(AuthSession Session, Account Account)?> FindAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the account again and stops every change of it until the end of the transaction.
    /// Always lock the account before its session, so two operations never wait for each other.
    /// </summary>
    Task<Account?> LockAccountAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Reads the session again and stops every change of it until the end of the transaction.</summary>
    Task<AuthSession?> LockSessionAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<IdentityProvider>> GetProvidersAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Ends one open session at once.</summary>
    Task RevokeAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Ends every open session of the account at once, and returns how many it ended.</summary>
    Task<int> RevokeAllAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(AuthSession session);
}
