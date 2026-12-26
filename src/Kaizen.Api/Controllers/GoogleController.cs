using Kaizen.Api.Auth;
using Kaizen.Api.Contracts;
using Kaizen.Api.Errors;
using Kaizen.Api.Http;
using Kaizen.Application.Auth;
using Kaizen.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Kaizen.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("auth/google")]
[Tags("Auth")]
public sealed partial class GoogleController(
    SessionCookie cookie,
    GoogleResultPage page,
    ILogger<GoogleController> logger) : ControllerBase
{
    [HttpGet("start", Name = "startGoogleSignIn")]
    [EndpointSummary("Go to Google to sign in")]
    [EndpointDescription("For a navigation of the browser, not for a script. Every result ends in a page of the web app.")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> Start(
        [FromQuery] string? locale,
        [FromServices] IRateLimiter limiter,
        [FromServices] IOptions<AuthOptions> options,
        CancellationToken cancellationToken)
    {
        if (!options.Value.Google.IsConfigured)
        {
            return Redirect(page.GetUrl(GoogleResultPage.Unavailable));
        }

        if (await limiter.CountAsync(
            RateLimit.StartGooglePerAddress, HttpContext.GetClientAddress(), cancellationToken) is { } wait)
        {
            return Redirect(page.GetUrl(AuthErrors.TooManyRequests(wait).Code));
        }

        var properties = new AuthenticationProperties();
        properties.Items[GoogleEvents.LanguageKey] = Locales.Read(locale).ToString();

        try
        {
            await HttpContext.ChallengeAsync(GoogleSetup.SchemeName, properties);
        }
        catch (InvalidOperationException exception)
        {
            // The handler could not read the public configuration of Google.
            LogUnavailable(exception.GetType().FullName);

            return Redirect(page.GetUrl(GoogleResultPage.Unavailable));
        }

        return new EmptyResult();
    }

    /// <summary>
    /// Describes the address in the contract. The OpenID Connect handler answers it before this action, which
    /// runs only when Google is not configured.
    /// </summary>
    [HttpGet("callback", Name = "finishGoogleSignIn")]
    [EndpointSummary("Receive the answer of Google")]
    [EndpointDescription("Only Google sends the browser here. Every result ends in a page of the web app.")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public IActionResult Finish() => Redirect(page.GetUrl(GoogleResultPage.Unavailable));

    [Consumes("application/json")]
    [HttpPost("confirm", Name = "confirmGoogleSignIn")]
    [EndpointSummary("Finish a Google sign-in with the link of the email")]
    [EndpointDescription("Creates the account or attaches Google to it, and sets the session cookie.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status410Gone, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<IActionResult> Confirm(
        ConsumeLinkRequest body,
        [FromServices] ConfirmGoogle confirm,
        CancellationToken cancellationToken)
    {
        var result = await confirm.ExecuteAsync(body.Token, HttpContext.GetClientAddress(), cancellationToken);

        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Error);
        }

        cookie.Write(Response, result.Value.Token);

        return NoContent();
    }

    [LoggerMessage(EventName = "google_unavailable", Level = LogLevel.Error, Message = "Google configuration was not read: {ExceptionType}")]
    private partial void LogUnavailable(string? exceptionType);
}
