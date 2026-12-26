using Kaizen.Api.Auth;
using Kaizen.Api.Contracts;
using Kaizen.Api.Errors;
using Kaizen.Application.Auth;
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
