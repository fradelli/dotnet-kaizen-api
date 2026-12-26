using System.ComponentModel.DataAnnotations;
using Kaizen.Domain.Auth;

namespace Kaizen.Api.Contracts;

/// <param name="Id">Never changes, even when the email or the sign-in method does.</param>
/// <param name="Email">The verified email of the account.</param>
/// <param name="SignInMethods">How the person can sign in to this account.</param>
internal sealed record CurrentAccountResponse(
    [property: Required] Guid Id,
    [property: Required] string Email,
    [property: Required] IReadOnlyList<SignInMethod> SignInMethods);
