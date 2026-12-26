using Kaizen.Application.Auth;
using Kaizen.Infrastructure.Persistence;

namespace Kaizen.Infrastructure.Auth;

internal sealed class AuthTransaction(KaizenDbContext context) : IAuthTransaction
{
    public async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var result = await work();
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return result;
    }
}
