using Kaizen.Application.Auth;

namespace Kaizen.Infrastructure.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>The one origin that the browser sees. Next.js and this API answer behind it.</summary>
    public string AppOrigin { get; init; } = string.Empty;

    /// <summary>Hides the addresses and the emails in the limit counters. A change restarts the counters.</summary>
    public string RateLimitSecret { get; init; } = string.Empty;

    /// <summary>When false, no method creates an account.</summary>
    public bool SignUpEnabled { get; init; }

    public AuthLimits Limits { get; init; } = new();
}

public sealed class AuthLimits
{
    public RateLimitRule RequestLinkPerAddress { get; init; } = new() { Permits = 5, Window = TimeSpan.FromMinutes(15) };

    public RateLimitRule RequestLinkPerEmail { get; init; } = new() { Permits = 3, Window = TimeSpan.FromMinutes(15) };

    public RateLimitRule ConsumeLinkPerAddress { get; init; } = new() { Permits = 10, Window = TimeSpan.FromMinutes(15) };

    public RateLimitRule CreateAccountPerAddress { get; init; } = new() { Permits = 3, Window = TimeSpan.FromDays(1) };

    public RateLimitRule CreateAccountInTotal { get; init; } = new() { Permits = 100, Window = TimeSpan.FromDays(1) };

    public RateLimitRule Get(RateLimit limit) => limit switch
    {
        RateLimit.RequestLinkPerAddress => RequestLinkPerAddress,
        RateLimit.RequestLinkPerEmail => RequestLinkPerEmail,
        RateLimit.ConsumeLinkPerAddress => ConsumeLinkPerAddress,
        RateLimit.CreateAccountPerAddress => CreateAccountPerAddress,
        RateLimit.CreateAccountInTotal => CreateAccountInTotal,
        _ => throw new ArgumentOutOfRangeException(nameof(limit), limit, "Unknown limit."),
    };
}

public sealed class RateLimitRule
{
    public int Permits { get; init; }

    public TimeSpan Window { get; init; }
}
