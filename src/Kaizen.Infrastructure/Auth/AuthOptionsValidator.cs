using System.Text;
using Kaizen.Application.Auth;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Kaizen.Infrastructure.Auth;

/// <summary>Names the variable that is wrong and never its value, which can be the secret.</summary>
public sealed class AuthOptionsValidator(IHostEnvironment environment) : IValidateOptions<AuthOptions>
{
    private const int MinimumSecretBytes = 32;

    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        if (!Uri.TryCreate(options.AppOrigin, UriKind.Absolute, out var url)
            || url.GetLeftPart(UriPartial.Authority) != options.AppOrigin
            || !(url.Scheme == Uri.UriSchemeHttps || (environment.IsDevelopment() && url.Scheme == Uri.UriSchemeHttp)))
        {
            failures.Add("Auth__AppOrigin must be an origin without path, with https outside development.");
        }

        if (Encoding.UTF8.GetByteCount(options.RateLimitSecret) < MinimumSecretBytes)
        {
            failures.Add($"Auth__RateLimitSecret must have at least {MinimumSecretBytes} characters.");
        }

        if (options.Google.ClientId.Length == 0 != (options.Google.ClientSecret.Length == 0))
        {
            failures.Add("Auth__Google__ClientId and Auth__Google__ClientSecret must both have a value or both be empty.");
        }

        if (options.Google.IsConfigured
            && string.IsNullOrWhiteSpace(options.KeysDirectory)
            && !environment.IsDevelopment())
        {
            failures.Add("Auth__KeysDirectory is required with Google sign-in outside development.");
        }

        foreach (var limit in Enum.GetValues<RateLimit>())
        {
            if (options.Limits.Get(limit) is not { Permits: > 0, Window: var window } || window <= TimeSpan.Zero)
            {
                failures.Add($"Auth__Limits__{limit} needs Permits and Window above zero.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
