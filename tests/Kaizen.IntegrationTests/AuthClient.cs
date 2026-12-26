using System.Net;
using Kaizen.Application.Auth;
using Kaizen.Application.Results;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kaizen.IntegrationTests;

/// <summary>
/// A browser that keeps no cookie, so each test chooses the token that it sends. No sign-in method exists
/// yet, so it opens a session as a method will: with <see cref="SessionOpener"/>, inside a transaction.
/// </summary>
internal sealed class AuthClient(ApiFactory factory) : IDisposable
{
    public const string CookieName = "__Host-kaizen_session";

    private readonly HttpClient _http =
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _http.Dispose();

    public async Task<Guid> CreateAccountAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<KaizenDbContext>();
        var account = new Account(Guid.CreateVersion7(), email, factory.Clock.GetUtcNow());
        context.Add(account);
        await context.SaveChangesAsync(Cancellation);

        return account.Id;
    }

    public async Task<Result<OpenedSession>> OpenAsync(Guid accountId, DateTimeOffset? startedAt = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var opener = scope.ServiceProvider.GetRequiredService<SessionOpener>();

        return await scope.ServiceProvider.GetRequiredService<IAuthTransaction>().RunAsync(
            () => opener.OpenAsync(
                accountId,
                SignInMethod.MagicLink,
                startedAt ?? factory.Clock.GetUtcNow(),
                Cancellation),
            Cancellation);
    }

    public async Task<string> SignInAsync(Guid accountId) => (await OpenAsync(accountId)).Value!.Token;

    public Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string? token,
        string? origin = ApiFactory.AppOrigin,
        HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        _http.DefaultRequestHeaders.Remove("Origin");

        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        if (token is not null)
        {
            request.Headers.Add("Cookie", $"{CookieName}={token}");
        }

        return _http.SendAsync(request, Cancellation);
    }

    /// <summary>Sends what the reader of Next.js sends: only the cookie.</summary>
    public Task<HttpResponseMessage> GetMeAsync(string? token) =>
        SendAsync(HttpMethod.Get, "/auth/me", token, origin: null);

    public async Task<HttpStatusCode> GetStatusAsync(string token)
    {
        using var response = await GetMeAsync(token);

        return response.StatusCode;
    }

    public async Task<object?> RunSqlAsync(string sql)
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);

        return await command.ExecuteScalarAsync(Cancellation);
    }
}
