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

public sealed record RequestMagicLinkRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(254)]
    public required string Email { get; init; }

    /// <summary>The language of the email.</summary>
    [AllowedValues(Locales.Portuguese, Locales.English)]
    public string Locale { get; init; } = Locales.English;
}

/// <param name="Status">Always <c>accepted</c>, whatever the email is.</param>
internal sealed record RequestMagicLinkResponse([property: Required] string Status)
{
    public static RequestMagicLinkResponse Accepted { get; } = new("accepted");
}

public sealed record ConsumeLinkRequest
{
    /// <summary>The value after <c>#token=</c> in the link.</summary>
    [Required]
    [StringLength(256, MinimumLength = 32)]
    public required string Token { get; init; }
}
