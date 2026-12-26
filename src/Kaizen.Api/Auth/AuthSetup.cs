using Kaizen.Application.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;

namespace Kaizen.Api.Auth;

internal static class AuthSetup
{
    /// <summary>
    /// An action that needs a session has <c>[Authorize]</c>. Without it the API does not read the session,
    /// so a health check or a sign-out needs no valid one.
    /// </summary>
    public static IServiceCollection AddSessionAuthentication(this IServiceCollection services)
    {
        // With one scheme, the framework would check the session on every request.
        AppContext.SetSwitch("Microsoft.AspNetCore.Authentication.SuppressAutoDefaultScheme", true);

        services
            .AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
                SessionAuthenticationHandler.SchemeName,
                configureOptions: null);
        services.AddAuthorizationBuilder().SetDefaultPolicy(
            new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(SessionAuthenticationHandler.SchemeName)
                .RequireAuthenticatedUser()
                .Build());
        services.AddSingleton<SessionCookie>();

        return services;
    }

    /// <summary>Returns the session of an action that has <c>[Authorize]</c>.</summary>
    public static CurrentSession GetCurrentSession(this HttpContext context) =>
        context.Features.GetRequiredFeature<CurrentSession>();
}
