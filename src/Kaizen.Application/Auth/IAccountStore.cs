using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

public interface IAccountStore
{
    Task<Account?> FindAsync(string email, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the account at once. It does nothing when another request already created the account of the email.
    /// </summary>
    Task TryCreateAsync(Account account, CancellationToken cancellationToken);
}
