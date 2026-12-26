using Kaizen.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Kaizen.Api.Auth;

internal static class GoogleSetup
{
    public const string SchemeName = "Google";
    public const string CallbackPath = "/auth/google/callback";

    private const string Authority = "https://accounts.google.com";

    /// <summary>Adds the authorization code flow. The handler answers <see cref="CallbackPath"/> itself.</summary>
    public static IServiceCollection AddGoogleSignIn(this IServiceCollection services)
    {
        services.AddSingleton<GoogleResultPage>();
        services.AddScoped<GoogleEvents>();
        services.AddAuthentication().AddOpenIdConnect(SchemeName, options => options.EventsType = typeof(GoogleEvents));
        services.AddOptions<OpenIdConnectOptions>(SchemeName)
            .Configure<IOptions<AuthOptions>, IHostEnvironment>(Configure);

        // These keys protect the state. A restart in the middle of a sign-in must not lose them.
        services.AddDataProtection().SetApplicationName("kaizen-api");
        services.AddOptions<KeyManagementOptions>()
            .Configure<IOptions<AuthOptions>, ILoggerFactory>((keys, auth, logs) =>
            {
                if (auth.Value.KeysDirectory is { Length: > 0 } directory)
                {
                    keys.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(directory), logs);
                }
            });

        return services;
    }

    /// <summary>
    /// Removes the flow when no client is configured. The framework would otherwise refuse every request of the
    /// API, because it checks the options of each scheme that has a callback.
    /// </summary>
    public static void RemoveUnconfiguredGoogle(this WebApplication app)
    {
        if (!app.Services.GetRequiredService<IOptions<AuthOptions>>().Value.Google.IsConfigured)
        {
            app.Services.GetRequiredService<IAuthenticationSchemeProvider>().RemoveScheme(SchemeName);
        }
    }

    private static void Configure(
        OpenIdConnectOptions options,
        IOptions<AuthOptions> auth,
        IHostEnvironment environment)
    {
        options.Authority = Authority;
        options.ClientId = auth.Value.Google.ClientId;
        options.ClientSecret = auth.Value.Google.ClientSecret;
        options.CallbackPath = CallbackPath;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("email");
        options.MapInboundClaims = false;
        options.DisableTelemetry = true;
        options.BackchannelTimeout = TimeSpan.FromSeconds(10);

        // Lax is enough for a GET callback. The default, None, needs https also in development.
        foreach (var cookie in new[] { options.CorrelationCookie, options.NonceCookie })
        {
            cookie.SameSite = SameSiteMode.Lax;
            cookie.SecurePolicy = environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
        }
    }
}
