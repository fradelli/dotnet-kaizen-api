using System.Security.Claims;
using Kaizen.Api.Http;
using Kaizen.Application.Auth;
using Kaizen.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace Kaizen.Api.Auth;

/// <summary>Joins the OpenID Connect handler to the Kaizen accounts. The handler creates no session of its own.</summary>
internal sealed partial class GoogleEvents(
    SignInWithGoogle signIn,
    SessionCookie cookie,
    GoogleResultPage page,
    IOptions<AuthOptions> options,
    TimeProvider clock,
    ILogger<GoogleEvents> logger) : OpenIdConnectEvents
{
    public const string LanguageKey = "language";

    private static readonly object _startedAtKey = new();

    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        // Never from the Host header, which the caller chooses.
        context.ProtocolMessage.RedirectUri = options.Value.AppOrigin + GoogleSetup.CallbackPath;

        return Task.CompletedTask;
    }

    public override Task MessageReceived(MessageReceivedContext context)
    {
        context.HttpContext.Items[_startedAtKey] = clock.GetUtcNow();

        return Task.CompletedTask;
    }

    /// <summary>
    /// Runs after every check of the handler. <c>TokenValidated</c> is too early: it comes before the check
    /// of the nonce.
    /// </summary>
    public override async Task TicketReceived(TicketReceivedContext context)
    {
        var claims = context.Principal!;
        var identity = new GoogleIdentity(
            claims.FindFirstValue("sub")!,
            claims.FindFirstValue("email") ?? string.Empty,
            string.Equals(claims.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase),
            claims.FindFirstValue("hd"));
        var language = Enum.Parse<LinkLanguage>(context.Properties!.Items[LanguageKey]!);

        var result = await signIn.ExecuteAsync(
            identity,
            language,
            context.HttpContext.GetClientAddress(),
            (DateTimeOffset)context.HttpContext.Items[_startedAtKey]!,
            context.HttpContext.RequestAborted);

        if (result.Value?.Session is { } session)
        {
            cookie.Write(context.Response, session.Token);
        }

        var outcome = result.IsSuccess
            ? result.Value.Session is null ? GoogleResultPage.CheckEmail : GoogleResultPage.SignedIn
            : result.Error.Code;
        Finish(context, outcome);
    }

    public override Task AccessDenied(AccessDeniedContext context)
    {
        Finish(context, GoogleResultPage.Cancelled);

        return Task.CompletedTask;
    }

    public override Task RemoteFailure(RemoteFailureContext context)
    {
        // The message can hold what the caller or Google sent, so only the type is logged.
        LogFailure(context.Failure?.GetType().FullName);
        Finish(context, GoogleResultPage.Failed);

        return Task.CompletedTask;
    }

    private void Finish(HandleRequestContext<RemoteAuthenticationOptions> context, string result) =>
        Finish(context.Response, result, context.HandleResponse);

    private void Finish(HttpResponse response, string result, Action handle)
    {
        response.Headers.CacheControl = "no-store";
        response.Redirect(page.GetUrl(result));
        handle();
    }

    [LoggerMessage(EventName = "google_sign_in_failed", Level = LogLevel.Warning, Message = "Google sign-in failed: {ExceptionType}")]
    private partial void LogFailure(string? exceptionType);
}
