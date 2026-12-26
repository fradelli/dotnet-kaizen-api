using System.Net;
using Kaizen.Domain.Auth;
using Microsoft.AspNetCore.WebUtilities;

namespace Kaizen.IntegrationTests;

public sealed class GoogleSignInTests(PostgresFixture postgres)
{
    private const string Gmail = "ana@gmail.com";
    private const string Email = "ana@example.com";
    private const string CountAccounts = "SELECT count(*) FROM auth.account";
    private const string CountIdentities = "SELECT count(*) FROM auth.account_identity";
    private const string CountSessions = "SELECT count(*) FROM auth.auth_session";

    private static readonly GoogleToken _outsideAddress = new(Email: Email);

    [Fact]
    public async Task Start_sends_the_browser_to_google_with_pkce_state_and_nonce()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        using var response = await client.SendAsync(HttpMethod.Get, "/auth/google/start", token: null, origin: null);
        var location = response.Headers.Location!;
        var query = QueryHelpers.ParseQuery(location.Query);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("https://accounts.google.com/o/oauth2/v2/auth", location.GetLeftPart(UriPartial.Path));
        Assert.Equal("https://app.example.com/auth/google/callback", query["redirect_uri"]);
        Assert.Equal("openid email", query["scope"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.NotEmpty(query["nonce"].ToString());
        Assert.NotEmpty(query["state"].ToString());
        Assert.Equal(2, response.Headers.GetValues("Set-Cookie").Count());
        Assert.All(response.Headers.GetValues("Set-Cookie"), cookie =>
        {
            Assert.Contains("path=/auth/google/callback; secure; samesite=lax; httponly", cookie, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(Gmail, null)]
    [InlineData(Email, "example.com")]
    public async Task Address_that_google_runs_creates_the_account_at_once(string email, string? domain)
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var google = new GoogleToken(Email: email) { HostedDomain = domain };

        var first = await client.SignInWithGoogleAsync(google);
        Assert.Equal("signed_in", first.Result);
        using var me = await client.GetMeAsync(first.Token);
        var body = await me.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains($"\"email\":\"{email}\"", body, StringComparison.Ordinal);
        Assert.Contains("""["google","magic_link"]""", body, StringComparison.Ordinal);

        // The subject finds the account, whatever the email is now.
        var second = await client.SignInWithGoogleAsync(google with { Email = "new@gmail.com", EmailVerified = false });
        Assert.Equal("signed_in", second.Result);
        Assert.Equal(1L, await client.RunSqlAsync(CountAccounts));
        Assert.Equal(email, await client.RunSqlAsync("SELECT email FROM auth.account"));
    }

    [Fact]
    public async Task Other_address_creates_the_account_only_after_the_link()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);

        var pending = await client.SignInWithGoogleAsync(_outsideAddress);
        Assert.Equal(("check_email", null), pending);
        Assert.Equal(0L, await client.RunSqlAsync(CountAccounts));

        var link = await factory.Inbox.ReadAsync();
        Assert.Equal((ChallengePurpose.GoogleSignup, Email), (link.Purpose, link.Email));
        using var confirmed = await client.ConfirmAsync(link.Token);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await client.GetStatusAsync(AuthClient.ReadToken(confirmed)));
        Assert.Equal("signed_in", (await client.SignInWithGoogleAsync(_outsideAddress)).Result);
        Assert.Equal(1L, await client.RunSqlAsync(CountIdentities));
    }

    [Theory]
    [InlineData(Gmail)]
    [InlineData(Email)]
    public async Task Existing_account_gets_google_only_after_the_link(string email)
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await client.CreateAccountAsync(email);
        var google = new GoogleToken(Email: email);

        Assert.Equal(("check_email", null), await client.SignInWithGoogleAsync(google));
        Assert.Equal(0L, await client.RunSqlAsync(CountIdentities));

        var link = await factory.Inbox.ReadAsync();
        Assert.Equal(ChallengePurpose.GoogleLink, link.Purpose);
        using var confirmed = await client.ConfirmAsync(link.Token);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        using var again = await client.ConfirmAsync(link.Token);
        await ErrorTests.AssertProblem(again, HttpStatusCode.Conflict, "link_already_used");

        Assert.Equal("signed_in", (await client.SignInWithGoogleAsync(google)).Result);
        using var magic = await client.ConsumeAsync((await client.GetLinkAsync(email)).Token);
        Assert.Equal(HttpStatusCode.NoContent, magic.StatusCode);
        Assert.Equal(1L, await client.RunSqlAsync(CountAccounts));
    }

    [Fact]
    public async Task Second_google_identity_for_an_account_is_refused()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await client.SignInWithGoogleAsync(new GoogleToken());

        var other = await client.SignInWithGoogleAsync(new GoogleToken(Subject: "subject-b"));

        Assert.Equal(("external_identity_conflict", null), other);
        Assert.Equal(1L, await client.RunSqlAsync(CountIdentities));
    }

    [Fact]
    public async Task Link_attaches_nothing_when_the_account_got_another_google_identity_meanwhile()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var id = await client.CreateAccountAsync(Email);
        await client.SignInWithGoogleAsync(_outsideAddress);
        var link = await factory.Inbox.ReadAsync();
        await client.RunSqlAsync(
            $"INSERT INTO auth.account_identity VALUES (gen_random_uuid(), '{id}', 'google', 'subject-b', now())");

        using var refused = await client.ConfirmAsync(link.Token);

        await ErrorTests.AssertProblem(refused, HttpStatusCode.Conflict, "external_identity_conflict");
        Assert.Equal(1L, await client.RunSqlAsync(CountIdentities));
        Assert.Equal(0L, await client.RunSqlAsync(CountSessions));
    }

    [Fact]
    public async Task Signup_link_does_not_attach_to_an_account_created_meanwhile()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await client.SignInWithGoogleAsync(_outsideAddress);
        var link = await factory.Inbox.ReadAsync();
        await client.CreateAccountAsync(Email);

        using var refused = await client.ConfirmAsync(link.Token);

        await ErrorTests.AssertProblem(refused, HttpStatusCode.Conflict, "sign_in_cancelled");
        Assert.Equal(0L, await client.RunSqlAsync(CountIdentities));
    }

    [Fact]
    public async Task Link_of_one_purpose_does_not_work_for_another()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await client.SignInWithGoogleAsync(_outsideAddress);
        var google = await factory.Inbox.ReadAsync();
        var magic = await client.GetLinkAsync(Email);

        using var consumed = await client.ConsumeAsync(google.Token);
        await ErrorTests.AssertProblem(consumed, HttpStatusCode.Unauthorized, "invalid_link");
        using var confirmed = await client.ConfirmAsync(magic.Token);
        await ErrorTests.AssertProblem(confirmed, HttpStatusCode.Unauthorized, "invalid_link");
        Assert.Equal(0L, await client.RunSqlAsync(CountAccounts));
    }

    [Fact]
    public async Task Two_first_sign_ins_at_the_same_time_reach_one_account()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var first = await client.ApproveAsync(new GoogleToken());
        var second = await client.ApproveAsync(new GoogleToken());

        // The counters come after the search for the account, so both requests have already found none.
        var results = await RowLock.MeetAsync(
            factory,
            "LOCK TABLE auth.auth_rate_limit IN EXCLUSIVE MODE; SELECT 1",
            () => client.ReturnAsync(first),
            () => client.ReturnAsync(second));

        Assert.All(results, result => Assert.Equal("signed_in", result.Result));
        Assert.Equal(1L, await client.RunSqlAsync(CountAccounts));
        Assert.Equal(1L, await client.RunSqlAsync(CountIdentities));
        Assert.Equal(2L, await client.RunSqlAsync(CountSessions));
    }

    [Fact]
    public async Task Account_created_by_another_method_meanwhile_still_needs_the_link()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var approved = await client.ApproveAsync(new GoogleToken());

        var results = await RowLock.MeetAsync(
            factory,
            $"""
            INSERT INTO auth.account (id, email, status, created_at)
            VALUES (gen_random_uuid(), '{Gmail}', 'active', now()) RETURNING id
            """,
            () => client.ReturnAsync(approved));

        Assert.Equal(("check_email", null), results.Single());
        Assert.Equal(0L, await client.RunSqlAsync(CountIdentities));
        Assert.Equal(ChallengePurpose.GoogleLink, (await factory.Inbox.ReadAsync()).Purpose);
    }

    public static TheoryData<GoogleToken, string> RefusedTokens => new()
    {
        { new GoogleToken { Issuer = "https://evil.example.com" }, "google_failed" },
        { new GoogleToken { Audience = "another-client" }, "google_failed" },
        { new GoogleToken { Nonce = "another-nonce" }, "google_failed" },
        { new GoogleToken { Age = TimeSpan.FromHours(2) }, "google_failed" },
        { new GoogleToken { HasForeignSignature = true }, "google_failed" },
        { new GoogleToken { EmailVerified = false }, "email_not_verified" },
    };

    [Theory]
    [MemberData(nameof(RefusedTokens), DisableDiscoveryEnumeration = true)]
    public async Task Token_that_fails_a_check_opens_nothing(GoogleToken token, string result)
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);

        Assert.Equal((result, null), await client.SignInWithGoogleAsync(token));
        Assert.Equal(0L, await client.RunSqlAsync(CountAccounts));
    }

    [Fact]
    public async Task Answer_without_the_cookies_of_the_start_or_with_an_unknown_code_is_refused()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var approved = await client.ApproveAsync(new GoogleToken());

        Assert.Equal(("google_failed", null), await client.ReturnAsync(approved with { Cookies = string.Empty }));
        Assert.Equal(("google_failed", null), await client.ReturnAsync(approved with { Path = "/auth/google/callback" }));
        Assert.Equal(
            ("google_failed", null),
            await client.ReturnAsync(approved with { Path = approved.Path.Replace("code-", "other-", StringComparison.Ordinal) }));
        Assert.Equal(0L, await client.RunSqlAsync(CountAccounts));
    }

    [Fact]
    public async Task Cancellation_and_unavailable_google_return_to_the_application()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var approved = await client.ApproveAsync(new GoogleToken());
        var cancelled = approved.Path[..approved.Path.IndexOf("&code=", StringComparison.Ordinal)] + "&error=access_denied";
        Assert.Equal(("google_cancelled", null), await client.ReturnAsync(approved with { Path = cancelled }));

        await using var offline = factory.CreateSibling();
        offline.Google.IsDown = true;
        using var offlineClient = new AuthClient(offline);
        Assert.Equal("google_unavailable", await offlineClient.StartAsync());

        await using var unconfigured = await postgres.CreateApiAsync();
        using var unconfiguredClient = new AuthClient(unconfigured);
        Assert.Equal("google_unavailable", await unconfiguredClient.StartAsync());
        Assert.Equal(
            ("google_unavailable", null),
            await unconfiguredClient.ReturnAsync(new ApprovedSignIn("/auth/google/callback?code=a", string.Empty)));
    }

    [Fact]
    public async Task Another_instance_with_the_same_keys_finishes_the_sign_in()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var approved = await client.ApproveAsync(new GoogleToken());

        await using var restarted = factory.CreateSibling();
        restarted.Google = factory.Google;
        using var afterRestart = new AuthClient(restarted);

        Assert.Equal("signed_in", (await afterRestart.ReturnAsync(approved)).Result);
    }

    [Fact]
    public async Task Closed_signup_refuses_a_new_account_and_keeps_the_answer_neutral()
    {
        await using var factory = await CreateAsync();
        factory.Settings["Auth:SignUpEnabled"] = "false";
        using var client = new AuthClient(factory);
        await client.CreateAccountAsync(Email);

        Assert.Equal(("sign_up_closed", null), await client.SignInWithGoogleAsync(new GoogleToken()));

        // Only the second one has an account, and only it receives an email.
        Assert.Equal(
            "check_email",
            (await client.SignInWithGoogleAsync(new GoogleToken("stranger", "stranger@example.com"))).Result);
        Assert.Equal("check_email", (await client.SignInWithGoogleAsync(_outsideAddress)).Result);
        Assert.Equal(Email, (await factory.Inbox.ReadAsync()).Email);
        Assert.Equal(1L, await client.RunSqlAsync(CountAccounts));
    }

    [Fact]
    public async Task Blocked_account_opens_no_session()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await client.SignInWithGoogleAsync(new GoogleToken());
        await client.RunSqlAsync("UPDATE auth.account SET status = 'blocked'");

        Assert.Equal(("account_blocked", null), await client.SignInWithGoogleAsync(new GoogleToken()));
    }

    [Fact]
    public async Task Start_has_its_own_limit_and_the_email_proof_shares_the_limit_of_links()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);

        for (var count = 0; count < 3; count++)
        {
            Assert.Equal("check_email", (await client.SignInWithGoogleAsync(_outsideAddress)).Result);
        }

        Assert.Equal(("rate_limited", null), await client.SignInWithGoogleAsync(_outsideAddress));
        using var magic = await client.RequestLinkAsync(Email);
        Assert.Equal(HttpStatusCode.TooManyRequests, magic.StatusCode);

        for (var count = 4; count < 20; count++)
        {
            Assert.Null(await client.StartAsync());
        }

        Assert.Equal("rate_limited", await client.StartAsync());
    }

    [Fact]
    public async Task Logs_have_no_personal_data_or_secret()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        var approved = await client.ApproveAsync(new GoogleToken());
        var session = (await client.ReturnAsync(approved)).Token!;
        var idToken = factory.Google.LastIdToken!;
        await client.SignInWithGoogleAsync(_outsideAddress with { Subject = "subject-b" });
        var link = await factory.Inbox.ReadAsync();
        await client.SignInWithGoogleAsync(new GoogleToken { Nonce = "another-nonce" });
        var refusedToken = factory.Google.LastIdToken!;
        var query = QueryHelpers.ParseQuery(new Uri($"https://api{approved.Path}").Query);
        string[] secrets =
        [
            Gmail, Email, "subject-a", "subject-b", session, idToken, refusedToken, link.Token,
            query["code"].ToString(), query["state"].ToString(), FakeGoogle.ClientSecret, "fake-access-token",
        ];

        Assert.Contains(factory.Logs, line => line.StartsWith("Google sign-in failed: ", StringComparison.Ordinal));
        Assert.DoesNotContain(factory.Logs, line => secrets
            .Any(secret => line.Contains(secret, StringComparison.OrdinalIgnoreCase)));
    }

    private async Task<ApiFactory> CreateAsync()
    {
        var factory = await postgres.CreateApiAsync();
        factory.UseGoogle();

        return factory;
    }
}
