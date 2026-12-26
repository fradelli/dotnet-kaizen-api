using System.Net;
using System.Net.Http.Json;
using Kaizen.Application.Auth;
using Kaizen.Infrastructure.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Kaizen.IntegrationTests;

public sealed class MagicLinkTests(PostgresFixture postgres)
{
    private const string Email = "ana@example.com";
    private const string CountAccounts = "SELECT count(*) FROM auth.account";
    private const string CountSessions = "SELECT count(*) FROM auth.auth_session";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task First_link_creates_the_account_and_the_next_one_opens_the_same()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var link = await client.GetLinkAsync(" Ana@Example.com ");
        Assert.Equal(Email, link.Email);
        Assert.Equal(0L, await client.RunSqlAsync(CountAccounts));

        using var response = await client.ConsumeAsync(link.Token);
        var token = AuthClient.ReadToken(response);
        var cookie = response.Headers.GetValues("Set-Cookie").Single();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Cancellation));
        Assert.Contains("; path=/; secure; samesite=lax; httponly", cookie, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(token));

        using var second = await client.ConsumeAsync((await client.GetLinkAsync(Email)).Token);
        Assert.NotEqual(token, AuthClient.ReadToken(second));
        Assert.Equal(1L, await client.RunSqlAsync(CountAccounts));
        Assert.Equal(2L, await client.RunSqlAsync(CountSessions));
    }

    [Fact]
    public async Task Closed_signup_gives_the_same_answer_and_only_an_account_gets_a_link()
    {
        await using var factory = await postgres.CreateApiAsync();
        factory.Settings["Auth:SignUpEnabled"] = "false";
        using var client = new AuthClient(factory);
        await client.CreateAccountAsync(Email);
        await client.CreateAccountAsync("blocked@example.com");
        await client.RunSqlAsync("UPDATE auth.account SET status = 'blocked' WHERE email LIKE 'blocked%'");

        foreach (var email in new[] { "stranger@example.com", "blocked@example.com", Email })
        {
            using var response = await client.RequestLinkAsync(email);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            Assert.Equal("""{"status":"accepted"}""", await response.Content.ReadAsStringAsync(Cancellation));
        }

        // The worker keeps the order, so a link for the others would arrive first.
        var link = await factory.Inbox.ReadAsync();
        Assert.Equal(Email, link.Email);
        using var signedIn = await client.ConsumeAsync(link.Token);
        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
    }

    [Fact]
    public async Task Signup_that_closes_after_the_email_creates_no_account_and_keeps_the_sessions()
    {
        await using var open = await postgres.CreateApiAsync();
        using var before = new AuthClient(open);
        var session = await before.SignInAsync(await before.CreateAccountAsync("other@example.com"));
        var link = await before.GetLinkAsync(Email);

        await using var closed = open.CreateSibling();
        closed.Settings["Auth:SignUpEnabled"] = "false";
        using var after = new AuthClient(closed);
        using var refused = await after.ConsumeAsync(link.Token);

        await ErrorTests.AssertProblem(refused, HttpStatusCode.Forbidden, "sign_up_closed");
        Assert.False(refused.Headers.Contains("Set-Cookie"));
        Assert.Equal(1L, await after.RunSqlAsync(CountAccounts));
        Assert.Equal(HttpStatusCode.OK, await after.GetStatusAsync(session));
    }

    [Fact]
    public async Task Link_works_once_even_with_two_clicks_at_the_same_time()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var link = await client.GetLinkAsync(Email);

        var responses = await RowLock.MeetAsync(
            factory,
            "SELECT id FROM auth.auth_challenge FOR UPDATE",
            () => client.ConsumeAsync(link.Token),
            () => client.ConsumeAsync(link.Token));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);
        await ErrorTests.AssertProblem(
            responses.Single(response => response.StatusCode != HttpStatusCode.NoContent),
            HttpStatusCode.Conflict,
            "link_already_used");
        Assert.Equal(1L, await client.RunSqlAsync(CountSessions));
    }

    [Fact]
    public async Task Link_that_meets_another_signup_of_the_email_opens_its_account()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var link = await client.GetLinkAsync(Email);

        var responses = await RowLock.MeetAsync(
            factory,
            $"""
            INSERT INTO auth.account (id, email, status, created_at)
            VALUES (gen_random_uuid(), '{Email}', 'active', now()) RETURNING id
            """,
            () => client.ConsumeAsync(link.Token));

        Assert.Equal(HttpStatusCode.NoContent, responses.Single().StatusCode);
        Assert.Equal(1L, await client.RunSqlAsync(CountAccounts));
    }

    [Theory]
    [InlineData(14, true)]
    [InlineData(15, false)]
    public async Task Link_works_for_15_minutes(int minutes, bool works)
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var link = await client.GetLinkAsync(Email);
        factory.Clock.Advance(TimeSpan.FromMinutes(minutes));
        using var response = await client.ConsumeAsync(link.Token);

        if (works)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
        else
        {
            await ErrorTests.AssertProblem(response, HttpStatusCode.Gone, "link_expired");
        }
    }

    [Fact]
    public async Task New_link_replaces_the_previous_one()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var older = await client.GetLinkAsync(Email);
        var newer = await client.GetLinkAsync(Email);

        using var refused = await client.ConsumeAsync(older.Token);
        await ErrorTests.AssertProblem(refused, HttpStatusCode.Conflict, "link_replaced");
        using var accepted = await client.ConsumeAsync(newer.Token);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
    }

    [Fact]
    public async Task Unknown_link_is_refused()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        using var response = await client.ConsumeAsync(new string('a', 43));

        await ErrorTests.AssertProblem(response, HttpStatusCode.Unauthorized, "invalid_link");
    }

    [Fact]
    public async Task Get_does_not_consume_the_link()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var link = await client.GetLinkAsync(Email);

        using var get = await client.SendAsync(
            HttpMethod.Get, $"/auth/magic-link/consume?token={link.Token}", token: null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, get.StatusCode);
        using var post = await client.ConsumeAsync(link.Token);
        Assert.Equal(HttpStatusCode.NoContent, post.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not an email")]
    [InlineData("ana@exa mple.com")]
    public async Task Malformed_email_is_a_validation_problem(string email)
    {
        await using var factory = new ApiFactory();
        using var client = new AuthClient(factory);
        using var response = await client.RequestLinkAsync(email);

        await ErrorTests.AssertProblem(response, HttpStatusCode.BadRequest, "validation_error");
    }

    [Fact]
    public async Task Failed_delivery_stops_nothing_and_no_log_has_the_email_or_the_token()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        factory.Inbox.IsDown = true;
        var lost = await client.GetLinkAsync(Email);
        factory.Inbox.IsDown = false;
        var link = await client.GetLinkAsync(Email);
        using var signedIn = await client.ConsumeAsync(link.Token);
        using var repeated = await client.ConsumeAsync(link.Token);
        var session = AuthClient.ReadToken(signedIn);
        string[] secrets =
        [
            Email, session, lost.Token, link.Token, OpaqueToken.Hash(lost.Token), OpaqueToken.Hash(link.Token),
        ];

        Assert.Contains("Link was not sent: System.InvalidOperationException ", factory.Logs);
        Assert.DoesNotContain(factory.Logs, line => secrets
            .Any(secret => line.Contains(secret, StringComparison.OrdinalIgnoreCase)));

        var rows = (string)(await client.RunSqlAsync(
            """
            SELECT concat(
                (SELECT json_agg(t) FROM auth.auth_challenge t),
                (SELECT json_agg(t) FROM auth.auth_rate_limit t))
            """))!;
        Assert.Contains(OpaqueToken.Hash(link.Token), rows, StringComparison.Ordinal);
        Assert.DoesNotContain(link.Token, rows, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, LinkLanguage.English)]
    [InlineData("en", LinkLanguage.English)]
    [InlineData("pt-BR", LinkLanguage.Portuguese)]
    public async Task Email_uses_the_language_of_the_request(string? locale, LinkLanguage language)
    {
        await using var factory = await postgres.CreateApiAsync();
        factory.UseGoogle();
        using var client = new AuthClient(factory);
        object body = locale is null ? new { email = Email } : new { email = Email, locale };
        using var response = await client.SendAsync(
            HttpMethod.Post, "/auth/magic-link/request", token: null, content: JsonContent.Create(body));
        Assert.Equal(language, (await factory.Inbox.ReadAsync()).Language);

        var google = await client.ApproveAsync(
            new GoogleToken(Email: Email),
            locale is null ? string.Empty : $"?locale={locale}");
        await client.ReturnAsync(google);
        Assert.Equal(language, (await factory.Inbox.ReadAsync()).Language);
    }

    [Fact]
    public async Task Cleaning_deletes_only_what_expired()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        await client.GetLinkAsync("old@example.com");
        factory.Clock.Advance(TimeSpan.FromDays(2));
        await client.GetLinkAsync(Email);

        await factory.Services.GetRequiredService<ExpiredDataCleaner>().CleanAsync(Cancellation);

        Assert.Equal(1L, await client.RunSqlAsync("SELECT count(*) FROM auth.auth_challenge"));
        Assert.Equal(Email, await client.RunSqlAsync("SELECT email FROM auth.auth_challenge"));

        // The address and the new email. The counter of the old email is gone.
        Assert.Equal(2L, await client.RunSqlAsync("SELECT count(*) FROM auth.auth_rate_limit"));
    }
}
