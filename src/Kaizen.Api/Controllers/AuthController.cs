using Kaizen.Api.Auth;
using Kaizen.Api.Contracts;
using Kaizen.Api.Errors;
using Kaizen.Api.Http;
using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kaizen.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("auth")]
[Tags("Auth")]
public sealed partial class AuthController(SessionCookie cookie, ILogger<AuthController> logger) : ControllerBase
{
    [Authorize]
    [HttpGet("me", Name = "getCurrentAccount")]
    [EndpointSummary("Check the session and get its account")]
    [ProducesResponseType<CurrentAccountResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<IActionResult> GetCurrentAccount(
        [FromServices] GetSignInMethods getMethods,
        CancellationToken cancellationToken)
    {
        var account = HttpContext.GetCurrentSession().Account;

        return Ok(new CurrentAccountResponse(
            account.Id,
            account.Email,
            await getMethods.ExecuteAsync(account.Id, cancellationToken)));
    }

    [Consumes("application/json")]
    [HttpPost("magic-link/request", Name = "requestMagicLink")]
    [EndpointSummary("Request a magic link")]
    [EndpointDescription("The answer is the same for every email, also when no link is sent.")]
    [ProducesResponseType<RequestMagicLinkResponse>(StatusCodes.Status202Accepted, "application/json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<IActionResult> RequestMagicLink(
        RequestMagicLinkRequest body,
        [FromServices] RequestLink request,
        CancellationToken cancellationToken)
    {
        if (EmailNormalizer.Normalize(body.Email) is not { } email)
        {
            ModelState.AddModelError(nameof(body.Email), "The domain is not valid.");

            return ValidationProblem();
        }

        return await request.ExecuteAsync(
            new LinkRequest(email, Locales.Read(body.Locale)),
            HttpContext.GetClientAddress(),
            cancellationToken) is { } error
            ? this.ToProblem(error)
            : Accepted(RequestMagicLinkResponse.Accepted);
    }

    [Consumes("application/json")]
    [HttpPost("magic-link/consume", Name = "consumeMagicLink")]
    [EndpointSummary("Sign in with a magic link")]
    [EndpointDescription("Sets the session cookie. The first sign-in creates the account.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status410Gone, "application/problem+json")]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<IActionResult> ConsumeMagicLink(
        ConsumeLinkRequest body,
        [FromServices] ConsumeMagicLink consume,
        CancellationToken cancellationToken)
    {
        var result = await consume.ExecuteAsync(body.Token, HttpContext.GetClientAddress(), cancellationToken);

        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Error);
        }

        cookie.Write(Response, result.Value.Token);

        return NoContent();
    }

    [Consumes("application/json")]
    [HttpPost("sign-out", Name = "signOut")]
    [EndpointSummary("End the session in use")]
    [EndpointDescription("The answer is the same when the session already ended.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SignOutCurrent([FromServices] SignOut signOut, CancellationToken cancellationToken)
    {
        if (cookie.Read(Request) is { } token)
        {
            await signOut.ExecuteAsync(token, cancellationToken);
        }

        cookie.Clear(Response);

        return NoContent();
    }

    [Authorize]
    [Consumes("application/json")]
    [HttpPost("sign-out-all", Name = "signOutAll")]
    [EndpointSummary("End every session of the account")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<IActionResult> SignOutAll([FromServices] SignOut signOut, CancellationToken cancellationToken)
    {
        var account = HttpContext.GetCurrentSession().Account;
        var count = await signOut.ExecuteForAllAsync(account.Id, cancellationToken);
        LogAllSessionsEnded(count);
        cookie.Clear(Response);

        return NoContent();
    }

    // The request ID in the scope of the log links it to the request. The account does not appear.
    [LoggerMessage(
        EventName = "all_sessions_ended",
        Level = LogLevel.Information,
        Message = "An account ended all its sessions: {SessionCount}")]
    private partial void LogAllSessionsEnded(int sessionCount);
}
