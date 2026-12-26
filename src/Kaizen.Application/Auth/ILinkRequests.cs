namespace Kaizen.Application.Auth;

/// <param name="Email">Where the link goes, in the form of <c>EmailNormalizer</c>.</param>
/// <param name="Language">The language of the email.</param>
/// <param name="GoogleSubject">The Google identity that waits for this proof, or null for a magic link.</param>
public sealed record LinkRequest(string Email, LinkLanguage Language, string? GoogleSubject = null);

/// <summary>
/// Holds the requests until a background worker runs <see cref="SendLink"/>. The answer leaves before the
/// API looks for the account, so neither its body nor its duration tells whether the account exists.
/// </summary>
public interface ILinkRequests
{
    /// <summary>Returns false when too many requests wait.</summary>
    bool TryAdd(LinkRequest request);
}
