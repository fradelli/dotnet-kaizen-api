namespace Kaizen.Application.Auth;

/// <summary>What a verified Google ID token says about the person.</summary>
/// <param name="Subject">The Google ID of the person. It never changes.</param>
/// <param name="Email">The address of the Google account.</param>
/// <param name="IsEmailVerified">Whether Google verified the address at some time.</param>
/// <param name="HostedDomain">The Google Workspace domain that owns the account.</param>
public sealed record GoogleIdentity(string Subject, string Email, bool IsEmailVerified, string? HostedDomain)
{
    /// <summary>
    /// Whether Google itself runs the mailbox, so the person controls it now. Of another address, Google only
    /// knows that the person controlled it once.
    /// </summary>
    public bool ProvesMailbox =>
        IsEmailVerified
        && (!string.IsNullOrEmpty(HostedDomain)
            || Email.Trim().EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase));
}
