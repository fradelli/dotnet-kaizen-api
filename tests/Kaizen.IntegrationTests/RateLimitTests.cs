using System.Net;

namespace Kaizen.IntegrationTests;

public sealed class RateLimitTests(PostgresFixture postgres)
{
    private const string Email = "ana@example.com";

    [Fact]
    public async Task Email_without_an_account_has_the_same_limit_and_it_ends_with_the_window()
    {
        await using var factory = await postgres.CreateApiAsync();
        factory.Settings["Auth:SignUpEnabled"] = "false";
        factory.Settings["Auth:Limits:RequestLinkPerAddress:Permits"] = "100";
        using var client = new AuthClient(factory);
        await client.CreateAccountAsync(Email);

        foreach (var email in new[] { Email, "stranger@example.com" })
        {
            await AssertAcceptedAsync(client, email, times: 3);
            using var limited = await client.RequestLinkAsync(email.ToUpperInvariant());
            await AssertLimitedAsync(limited, TimeSpan.FromMinutes(15));
        }

        factory.Clock.Advance(TimeSpan.FromMinutes(15));
        await AssertAcceptedAsync(client, Email, times: 1);
    }

    [Fact]
    public async Task Requests_at_the_same_time_do_not_pass_the_limit_of_the_address()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 12).Select(number => client.RequestLinkAsync($"person{number}@example.com")));

        Assert.Equal(5, responses.Count(response => response.StatusCode == HttpStatusCode.Accepted));
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    [InlineData("2001:db8:0:1::1", "2001:db8:0:1:ffff::2", true)]
    [InlineData("2001:db8:0:1::1", "2001:db8:0:2::1", false)]
    public async Task Another_instance_keeps_the_limit_of_the_same_network(string first, string second, bool limited)
    {
        await using var factory = await postgres.CreateApiAsync();
        await using var one = factory.CreateSibling(IPAddress.Parse(first));
        await using var other = factory.CreateSibling(IPAddress.Parse(second));
        using var firstClient = new AuthClient(one);
        using var secondClient = new AuthClient(other);

        for (var number = 0; number < 5; number++)
        {
            await AssertAcceptedAsync(firstClient, $"person{number}@example.com", times: 1);
        }

        using var response = await secondClient.RequestLinkAsync(Email);
        Assert.Equal(limited ? HttpStatusCode.TooManyRequests : HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task Link_use_has_its_own_limit()
    {
        await using var factory = await postgres.CreateApiAsync();
        using var client = new AuthClient(factory);
        var link = await client.GetLinkAsync(Email);

        for (var count = 0; count < 10; count++)
        {
            using var refused = await client.ConsumeAsync(new string('a', 43));
            Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        }

        using var limited = await client.ConsumeAsync(link.Token);
        await AssertLimitedAsync(limited, TimeSpan.FromMinutes(15));
    }

    [Theory]
    [InlineData("CreateAccountPerAddress")]
    [InlineData("CreateAccountInTotal")]
    public async Task New_accounts_have_a_limit_and_existing_ones_still_sign_in(string limit)
    {
        await using var factory = await postgres.CreateApiAsync();
        factory.Settings[$"Auth:Limits:{limit}:Permits"] = "1";
        using var client = new AuthClient(factory);

        using var created = await client.ConsumeAsync((await client.GetLinkAsync(Email)).Token);
        Assert.Equal(HttpStatusCode.NoContent, created.StatusCode);
        using var limited = await client.ConsumeAsync((await client.GetLinkAsync("other@example.com")).Token);
        await AssertLimitedAsync(limited, TimeSpan.FromDays(1));
        using var signedIn = await client.ConsumeAsync((await client.GetLinkAsync(Email)).Token);
        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
        Assert.Equal(1L, await client.RunSqlAsync("SELECT count(*) FROM auth.account"));
    }

    [Fact]
    public async Task Counters_hold_no_email_or_address()
    {
        await using var factory = await postgres.CreateApiAsync();
        await using var caller = factory.CreateSibling(IPAddress.Parse("203.0.113.7"));
        using var client = new AuthClient(caller);
        await AssertAcceptedAsync(client, Email, times: 1);

        var rows = (string)(await client.RunSqlAsync("SELECT json_agg(t)::text FROM auth.auth_rate_limit t"))!;

        Assert.Contains("request_link_per_address", rows, StringComparison.Ordinal);
        Assert.DoesNotContain(Email, rows, StringComparison.Ordinal);
        Assert.DoesNotContain("203.0.113.7", rows, StringComparison.Ordinal);
    }

    private static async Task AssertAcceptedAsync(AuthClient client, string email, int times)
    {
        for (var count = 0; count < times; count++)
        {
            using var response = await client.RequestLinkAsync(email);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }
    }

    private static async Task AssertLimitedAsync(HttpResponseMessage response, TimeSpan window)
    {
        await ErrorTests.AssertProblem(response, HttpStatusCode.TooManyRequests, "rate_limited");
        Assert.InRange(response.Headers.RetryAfter!.Delta!.Value, window - TimeSpan.FromMinutes(2), window);
    }
}
