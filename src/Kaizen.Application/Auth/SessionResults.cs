using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

/// <summary>A new session. The token exists only here and in the cookie of the browser.</summary>
public sealed record OpenedSession(Guid AccountId, Guid SessionId, string Token);

/// <summary>The account and the session of the current request.</summary>
public sealed record CurrentSession(Account Account, Guid SessionId);
