using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kaizen.Infrastructure.Auth;

internal sealed class AccountStore(KaizenDbContext context) : IAccountStore
{
    // Not tracked: SessionOpener reads the account again under a lock.
    public Task<Account?> FindAsync(string email, CancellationToken cancellationToken) =>
        context.Set<Account>().AsNoTracking()
            .SingleOrDefaultAsync(account => account.Email == email, cancellationToken);

    public Task<Account?> FindByIdentityAsync(
        IdentityProvider provider,
        string subject,
        CancellationToken cancellationToken) =>
        context.Set<AccountIdentity>()
            .Where(identity => identity.Provider == provider && identity.Subject == subject)
            .Join(
                context.Set<Account>(),
                identity => identity.AccountId,
                account => account.Id,
                (identity, account) => account)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public void Add(AccountIdentity identity) => context.Add(identity);

    public async Task<bool> TryCreateAsync(Account account, CancellationToken cancellationToken)
    {
        var status = SnakeCaseEnumConverter<AccountStatus>.ToText(account.Status);

        // EF Core has no insert that ignores a conflict, and a failed one would end the transaction.
        var rows = await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO auth.account (id, email, status, created_at)
            VALUES ({account.Id}, {account.Email}, {status}, {account.CreatedAt})
            ON CONFLICT (email) DO NOTHING
            """,
            cancellationToken);

        return rows == 1;
    }
}
