using System.Net;
using System.Net.Http.Json;
using Kaizen.Application.Auth;
using Kaizen.Application.Results;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kaizen.IntegrationTests;

/// <param name="Path">Where Google sends the browser.</param>
/// <param name="Cookies">What the browser received at the start.</param>
internal sealed record ApprovedSignIn(string Path, string Cookies);

/// <summary>
/// A browser that keeps no cookie, so each test chooses the token that it sends. A test about sessions opens
/// one directly with <see cref="SessionOpener"/>. A test about a sign-in method uses its endpoints.
/// </summary>
internal sealed class AuthClient(ApiFactory factory) : IDisposable
{
    public const string CookieName = "__Host-kaizen_session";

    private readonly HttpClient _http =
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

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

    public Task<HttpResponseMessage> RequestLinkAsync(string email) =>
        SendAsync(HttpMethod.Post, "/auth/magic-link/request", token: null, content: JsonContent.Create(new { email }));

    /// <summary>Asks for a link and waits for its email.</summary>
    public async Task<SentLink> GetLinkAsync(string email)
    {
        using var response = await RequestLinkAsync(email);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        return await factory.Inbox.ReadAsync();
    }

    public Task<HttpResponseMessage> ConsumeAsync(string token) =>
        SendAsync(HttpMethod.Post, "/auth/magic-link/consume", token: null, content: JsonContent.Create(new { token }));

    public Task<HttpResponseMessage> ConfirmAsync(string token) =>
        SendAsync(HttpMethod.Post, "/auth/google/confirm", token: null, content: JsonContent.Create(new { token }));

    /// <summary>Starts a Google sign-in. Returns null when it reaches Google, or the result of the page.</summary>
    public async Task<string?> StartAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "/auth/google/start", token: null, origin: null);

        return response.Headers.Location!.Host == "accounts.google.com" ? null : ReadResult(response);
    }

    /// <summary>Goes to Google and accepts, without coming back.</summary>
    public async Task<ApprovedSignIn> ApproveAsync(GoogleToken google, string query = "")
    {
        using var response = await SendAsync(HttpMethod.Get, $"/auth/google/start{query}", token: null, origin: null);
        Assert.StartsWith("https://accounts.google.com/", $"{response.Headers.Location}", StringComparison.Ordinal);
        var cookies = response.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0]);

        return new ApprovedSignIn(
            factory.Google.Approve(response.Headers.Location!, google),
            string.Join("; ", cookies));
    }

    /// <summary>Comes back from Google. Returns the result of the page and the session token, when there is one.</summary>
    public async Task<(string Result, string? Token)> ReturnAsync(ApprovedSignIn approved)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, approved.Path);
        request.Headers.TryAddWithoutValidation("Cookie", approved.Cookies);
        using var response = await _http.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var session = response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.SingleOrDefault(cookie => cookie.StartsWith(CookieName, StringComparison.Ordinal))
            : null;

        return (ReadResult(response), session?.Split(';')[0][$"{CookieName}=".Length..]);
    }

    public async Task<(string Result, string? Token)> SignInWithGoogleAsync(GoogleToken google) =>
        await ReturnAsync(await ApproveAsync(google));

    private static string ReadResult(HttpResponseMessage response)
    {
        const string page = "https://app.example.com/sign-in/google?result=";
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith(page, location, StringComparison.Ordinal);

        return location[page.Length..];
    }

    /// <summary>Reads the session token that a sign-in wrote in the cookie.</summary>
    public static string ReadToken(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single().Split(';')[0][$"{CookieName}=".Length..];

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
