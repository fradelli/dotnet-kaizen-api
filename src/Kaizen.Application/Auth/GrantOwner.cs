using Kaizen.Application.Results;
using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>Lets the email of the owner create its account with Google. An operator runs it.</summary>
public sealed class GrantOwner(IOwnerGrantStore grants, TimeProvider clock)
{
    /// <summary>Returns when the grant ends.</summary>
    public async Task<Result<DateTimeOffset>> ExecuteAsync(string email, CancellationToken cancellationToken)
    {
        var expiresAt = clock.GetUtcNow() + OwnerGrant.Lifetime;

        return await grants.TryGrantAsync(email, expiresAt, cancellationToken)
            ? expiresAt
            : AuthErrors.OwnerExists;
    }
}
