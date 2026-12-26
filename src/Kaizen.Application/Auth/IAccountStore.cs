using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

public interface IAccountStore
{
    Task<Account?> FindAsync(string email, CancellationToken cancellationToken);

    Task<Account?> FindByIdentityAsync(
        IdentityProvider provider,
        string subject,
        CancellationToken cancellationToken);

    /// <summary>
    /// Saves the account at once. Returns false when another request already created the account of
    /// the email.
    /// </summary>
    Task<bool> TryCreateAsync(Account account, CancellationToken cancellationToken);

    void Add(AccountIdentity identity);
}
