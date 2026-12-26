using Kaizen.Api.Errors;
using Kaizen.Application.Errors;
using Kaizen.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace Kaizen.Api.Http;

/// <summary>
/// Refuses a request that can change state when its <c>Origin</c> is missing or is not the application.
/// It stops another site from using the session cookie of the person.
/// </summary>
internal sealed class AppOriginMiddleware(
    RequestDelegate next,
    IOptions<AuthOptions> options,
    IProblemDetailsService problemDetails)
{
    private static readonly ApplicationError _refused =
        new(ErrorKind.Forbidden, "origin_not_allowed", "The request must come from the application.");

    public Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

        return isRead || context.Request.Headers.Origin.ToString() == options.Value.AppOrigin
            ? next(context)
            : problemDetails.WriteErrorAsync(context, _refused);
    }
}
