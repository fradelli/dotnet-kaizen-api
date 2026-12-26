namespace Kaizen.Application.Auth;

/// <summary>
/// Holds the requests until a background worker runs <see cref="SendMagicLink"/>. The answer leaves before the
/// API looks for the account, so neither its body nor its duration tells whether the account exists.
/// </summary>
public interface IMagicLinkRequests
{
    /// <summary>Returns false when too many requests wait.</summary>
    bool TryAdd(string email);
}
