using System.Net;
using Kaizen.Application.Auth;
using Npgsql;

namespace Kaizen.IntegrationTests;

public sealed class SessionTests(PostgresFixture postgres)
{
    private const string Email = "ana@example.com";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Session_shows_its_account_and_the_sign_in_methods()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        var token = await client.SignInAsync(id);

        Assert.Equal(
            $$"""{"id":"{{id}}","email":"ana@example.com","signInMethods":["magic_link"]}""",
            await ReadMeAsync(client, token));

        await client.RunSqlAsync(
            $"INSERT INTO auth.account_identity VALUES (gen_random_uuid(), '{id}', 'google', 'subject', now())");
        Assert.Contains("""["google","magic_link"]""", await ReadMeAsync(client, token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task Missing_or_unknown_token_is_refused(string? token)
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);

        await AssertRefusedAsync(client, token);
        using var response = await client.SendAsync(HttpMethod.Post, "/auth/sign-out-all", token);
        await ErrorTests.AssertProblem(response, HttpStatusCode.Unauthorized, "invalid_session");
    }

    [Fact]
    public async Task Session_ends_after_30_days_without_use()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        var used = await client.SignInAsync(id);
        var idle = await client.SignInAsync(id);

        factory.Clock.Advance(TimeSpan.FromDays(29));
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(used));
        factory.Clock.Advance(TimeSpan.FromDays(1));

        await AssertRefusedAsync(client, idle);
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(used));
        factory.Clock.Advance(TimeSpan.FromDays(29));
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(used));
    }

    [Fact]
    public async Task Session_in_use_ends_90_days_after_the_sign_in()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));

        for (var day = 1; day < 90; day++)
        {
            factory.Clock.Advance(TimeSpan.FromDays(1));
            Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(token));
        }

        factory.Clock.Advance(TimeSpan.FromDays(1));
        await AssertRefusedAsync(client, token);
    }

    [Fact]
    public async Task Check_extends_the_session_at_most_once_in_24_hours()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));
        var version = await ReadVersionAsync(client);

        factory.Clock.Advance(TimeSpan.FromHours(23));
        await client.GetStatusAsync(token);
        Assert.Equal(version, await ReadVersionAsync(client));

        factory.Clock.Advance(TimeSpan.FromHours(1));
        await client.GetStatusAsync(token);
        var extended = await ReadVersionAsync(client);
        Assert.NotEqual(version, extended);

        await client.GetStatusAsync(token);
        Assert.Equal(extended, await ReadVersionAsync(client));
    }

    [Fact]
    public async Task Two_checks_at_the_same_time_succeed_and_write_once()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));
        await using var database = NpgsqlDataSource.Create(factory.Settings["Database:MigrationConnectionString"]);
        await using var countWrites = database.CreateCommand(
            """
            CREATE TABLE auth.write_log (at timestamptz);
            CREATE FUNCTION auth.log_write() RETURNS trigger LANGUAGE plpgsql
                AS 'BEGIN INSERT INTO auth.write_log VALUES (now()); RETURN NEW; END';
            CREATE TRIGGER log_write BEFORE UPDATE ON auth.auth_session
                FOR EACH ROW EXECUTE FUNCTION auth.log_write();
            """);
        await countWrites.ExecuteNonQueryAsync(Cancellation);
        factory.Clock.Advance(TimeSpan.FromHours(24));

        var responses = await RowLock.MeetAsync(
            factory,
            "SELECT id FROM auth.account FOR UPDATE",
            () => client.GetMeAsync(token),
            () => client.GetMeAsync(token));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(1L, await client.RunSqlAsync("SELECT count(*) FROM auth.write_log"));
    }

    [Theory]
    [InlineData("UPDATE auth.auth_session SET revoked_at = now() RETURNING id")]
    [InlineData("UPDATE auth.account SET status = 'blocked' RETURNING id")]
    public async Task Check_that_waits_for_a_revocation_is_refused_and_extends_nothing(string sql)
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));
        var expiry = await client.RunSqlAsync("SELECT expires_at FROM auth.auth_session");
        factory.Clock.Advance(TimeSpan.FromHours(24));

        var responses = await RowLock.MeetAsync(factory, sql, () => client.GetMeAsync(token));

        await ErrorTests.AssertProblem(responses.Single(), HttpStatusCode.Unauthorized, "invalid_session");
        Assert.Equal(expiry, await client.RunSqlAsync("SELECT expires_at FROM auth.auth_session"));
        await AssertRefusedAsync(client, token);
    }

    [Fact]
    public async Task Revocation_that_waits_for_an_extension_still_ends_the_session()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));
        factory.Clock.Advance(TimeSpan.FromHours(24));

        var responses = await RowLock.MeetAsync(
            factory,
            "UPDATE auth.auth_session SET expires_at = expires_at + interval '1 day' RETURNING id",
            () => client.SendAsync(HttpMethod.Post, "/auth/sign-out", token));

        Assert.Equal(HttpStatusCode.NoContent, responses.Single().StatusCode);
        await AssertRefusedAsync(client, token);
    }

    [Fact]
    public async Task Sign_out_ends_only_the_session_in_use_and_clears_the_cookie()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        var phone = await client.SignInAsync(id);
        var laptop = await client.SignInAsync(id);

        // The second sign-out finds the session ended, and answers the same.
        foreach (var token in new[] { phone, phone, null })
        {
            using var response = await client.SendAsync(HttpMethod.Post, "/auth/sign-out", token);
            AssertSignedOut(response);
        }

        await AssertRefusedAsync(client, phone);
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(laptop));
    }

    [Fact]
    public async Task Sign_out_all_ends_every_session_of_the_account_only()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        var other = await client.SignInAsync(await client.CreateAccountAsync("other@example.com"));
        var phone = await client.SignInAsync(id);
        var laptop = await client.SignInAsync(id);
        using var response = await client.SendAsync(HttpMethod.Post, "/auth/sign-out-all", laptop);

        AssertSignedOut(response);
        await AssertRefusedAsync(client, phone);
        await AssertRefusedAsync(client, laptop);
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(other));
        Assert.Contains("An account ended all its sessions: 2 ", factory.Logs);
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(await client.SignInAsync(id)));
    }

    [Fact]
    public async Task Sign_in_that_started_before_a_sign_out_all_opens_no_session()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        var token = await client.SignInAsync(id);
        var startedAt = factory.Clock.GetUtcNow();
        using var response = await client.SendAsync(HttpMethod.Post, "/auth/sign-out-all", token);

        Assert.Equal(AuthErrors.SignInCancelled, (await client.OpenAsync(id, startedAt)).Error);
        Assert.Equal(1L, await client.RunSqlAsync("SELECT count(*) FROM auth.auth_session"));
    }

    [Theory]
    [InlineData("UPDATE auth.account SET sessions_revoked_at = now() RETURNING id", "sign_in_cancelled")]
    [InlineData("UPDATE auth.account SET status = 'blocked' RETURNING id", "account_blocked")]
    public async Task Sign_in_that_waits_for_a_revocation_opens_no_session(string sql, string code)
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        var startedAt = factory.Clock.GetUtcNow().AddMinutes(-1);

        var results = await RowLock.MeetAsync(factory, sql, () => client.OpenAsync(id, startedAt));

        Assert.Equal(code, results.Single().Error?.Code);
        Assert.Equal(0L, await client.RunSqlAsync("SELECT count(*) FROM auth.auth_session"));
    }

    [Fact]
    public async Task Blocked_account_opens_no_session_and_loses_the_open_ones()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        var token = await client.SignInAsync(id);
        await client.RunSqlAsync("UPDATE auth.account SET status = 'blocked'");

        await AssertRefusedAsync(client, token);
        Assert.Equal(AuthErrors.AccountBlocked, (await client.OpenAsync(id)).Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("https://evil.example.com")]
    [InlineData("http://app.example.com")]
    public async Task Change_from_another_origin_is_refused(string? origin)
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));

        foreach (var path in new[] { "/auth/sign-out", "/auth/sign-out-all" })
        {
            using var response = await client.SendAsync(HttpMethod.Post, path, token, origin);
            await ErrorTests.AssertProblem(response, HttpStatusCode.Forbidden, "origin_not_allowed");
        }

        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(token));
    }

    [Fact]
    public async Task Change_with_a_form_is_refused()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));
        using var form = new FormUrlEncodedContent([]);
        using var response = await client.SendAsync(HttpMethod.Post, "/auth/sign-out", token, content: form);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(token));
    }

    [Fact]
    public async Task Same_email_or_provider_subject_cannot_belong_to_two_accounts()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var first = await client.CreateAccountAsync(Email);
        var second = await client.CreateAccountAsync("other@example.com");
        string Link(Guid id, string subject) =>
            $"INSERT INTO auth.account_identity VALUES (gen_random_uuid(), '{id}', 'google', '{subject}', now())";
        await client.RunSqlAsync(Link(first, "a"));

        foreach (var sql in new[]
        {
            $"UPDATE auth.account SET email = '{Email}' WHERE id = '{second}'",
            Link(second, "a"),
            Link(first, "b"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => client.RunSqlAsync(sql));
            Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
        }
    }

    [Fact]
    public async Task Database_and_logs_hold_no_token_and_the_logs_hold_no_email()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var token = await client.SignInAsync(await client.CreateAccountAsync(Email));
        factory.Clock.Advance(TimeSpan.FromHours(24));
        await client.GetStatusAsync(token);
        using var signOutAll = await client.SendAsync(HttpMethod.Post, "/auth/sign-out-all", token);
        await AssertRefusedAsync(client, token);
        using var signOut = await client.SendAsync(HttpMethod.Post, "/auth/sign-out", token);
        var hash = OpaqueToken.Hash(token);

        Assert.Contains(factory.Logs, line => line.Contains("/auth/me", StringComparison.Ordinal));
        Assert.DoesNotContain(factory.Logs, line => new[] { token, hash, Email, "kaizen_session" }
            .Any(value => line.Contains(value, StringComparison.OrdinalIgnoreCase)));

        var rows = (string)(await client.RunSqlAsync(
            "SELECT concat((SELECT json_agg(t) FROM auth.auth_session t), (SELECT json_agg(t) FROM auth.account t))"))!;
        Assert.Contains(hash, rows, StringComparison.Ordinal);
        Assert.DoesNotContain(token, rows, StringComparison.Ordinal);
    }

    private static async Task<string> ReadMeAsync(AuthClient client, string token)
    {
        using var response = await client.GetMeAsync(token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);

        return await response.Content.ReadAsStringAsync(Cancellation);
    }

    private static async Task AssertRefusedAsync(AuthClient client, string? token)
    {
        using var response = await client.GetMeAsync(token);

        await ErrorTests.AssertProblem(response, HttpStatusCode.Unauthorized, "invalid_session");
    }

    private static void AssertSignedOut(HttpResponseMessage response)
    {
        var cookie = response.Headers.GetValues("Set-Cookie").Single();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.StartsWith($"{AuthClient.CookieName}=; expires=Thu, 01 Jan 1970", cookie, StringComparison.Ordinal);

        // Without these the browser ignores the change of a __Host- cookie.
        Assert.Contains("; path=/; secure;", cookie, StringComparison.Ordinal);
    }

    /// <summary>PostgreSQL gives a row a new version for each write.</summary>
    private static async Task<string> ReadVersionAsync(AuthClient client) =>
        (string)(await client.RunSqlAsync("SELECT xmin::text FROM auth.auth_session"))!;
}
