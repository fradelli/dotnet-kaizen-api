using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Kaizen.Infrastructure.Auth;

/// <summary>Names the variable that is wrong and never its value.</summary>
public sealed class AuthOptionsValidator(IHostEnvironment environment) : IValidateOptions<AuthOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return Uri.TryCreate(options.AppOrigin, UriKind.Absolute, out var url)
            && url.GetLeftPart(UriPartial.Authority) == options.AppOrigin
            && (url.Scheme == Uri.UriSchemeHttps || (environment.IsDevelopment() && url.Scheme == Uri.UriSchemeHttp))
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(
                    "Auth__AppOrigin must be an origin without path, with https outside development.");
    }
}
