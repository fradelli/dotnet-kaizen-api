using Kaizen.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace Kaizen.Api.Auth;

/// <summary>
/// The page of the web app that ends a Google sign-in. The browser navigates to the API and back, so it needs a
/// page and not a JSON body.
/// </summary>
public sealed class GoogleResultPage(IOptions<AuthOptions> options)
{
    public const string SignedIn = "signed_in";
    public const string CheckEmail = "check_email";
    public const string Cancelled = "google_cancelled";
    public const string Failed = "google_failed";
    public const string Unavailable = "google_unavailable";

    /// <param name="result">One of the constants, or the code of an error.</param>
    public string GetUrl(string result) => $"{options.Value.AppOrigin}/sign-in/google?result={result}";
}
