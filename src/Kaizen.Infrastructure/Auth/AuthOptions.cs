namespace Kaizen.Infrastructure.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>The one origin that the browser sees. Next.js and this API answer behind it.</summary>
    public string AppOrigin { get; init; } = string.Empty;
}
