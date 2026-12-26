using System.Globalization;
using Kaizen.Api.Auth;
using Kaizen.Domain.Auth;

namespace Kaizen.IntegrationTests;

public sealed class OwnerTests(PostgresFixture postgres)
{
    private const string Gmail = "owner@gmail.com";
    private const string Email = "owner@example.com";

    [Fact]
    public async Task Granted_email_becomes_the_owner_with_signup_closed_and_only_once()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        Assert.Equal((1, "No owner yet."), await ShowAsync(factory));

        // A new grant replaces the unused one.
        Assert.Equal(0, (await GrantAsync(factory, "wrong@gmail.com")).Code);
        var (code, output) = await GrantAsync(factory, " Owner@Gmail.com ");
        Assert.Equal(0, code);
        Assert.DoesNotContain("owner@", output, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("sign_up_closed", (await client.SignInWithGoogleAsync(new GoogleToken("a", "wrong@gmail.com"))).Result);
        Assert.Equal("signed_in", (await client.SignInWithGoogleAsync(new GoogleToken("b", Gmail))).Result);

        var id = (Guid)(await client.RunSqlAsync("SELECT id FROM auth.account"))!;
        Assert.Equal((0, id.ToString()), await ShowAsync(factory));
        Assert.Equal(DBNull.Value, await client.RunSqlAsync("SELECT email FROM auth.owner_grant"));

        var (again, refusal) = await GrantAsync(factory, "other@gmail.com");
        Assert.Equal(1, again);
        Assert.EndsWith("The owner already exists.", refusal, StringComparison.Ordinal);
        Assert.Equal("sign_up_closed", (await client.SignInWithGoogleAsync(new GoogleToken("c", "other@gmail.com"))).Result);
    }

    [Fact]
    public async Task Owner_with_another_address_confirms_the_email_first()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await GrantAsync(factory, Email);

        Assert.Equal("check_email", (await client.SignInWithGoogleAsync(new GoogleToken("a", Email))).Result);
        Assert.Equal(1, (await ShowAsync(factory)).Code);
        var link = await factory.Inbox.ReadAsync();
        Assert.Equal(ChallengePurpose.GoogleSignup, link.Purpose);
        using var confirmed = await client.ConfirmAsync(link.Token);

        Assert.True(confirmed.IsSuccessStatusCode);
        Assert.Equal(0, (await ShowAsync(factory)).Code);
    }

    [Fact]
    public async Task Grant_ends_after_one_hour()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await GrantAsync(factory, Gmail);
        factory.Clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal("sign_up_closed", (await client.SignInWithGoogleAsync(new GoogleToken("a", Gmail))).Result);
        Assert.Equal(1, (await ShowAsync(factory)).Code);
    }

    [Fact]
    public async Task Magic_link_does_not_use_the_grant()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);
        await GrantAsync(factory, Gmail);
        await client.CreateAccountAsync("known@example.com");
        using var owner = await client.RequestLinkAsync(Gmail);

        // The worker keeps the order, so a link for the owner would arrive first.
        Assert.Equal("known@example.com", (await client.GetLinkAsync("known@example.com")).Email);
    }

    [Fact]
    public async Task Text_that_is_not_an_email_creates_no_grant()
    {
        await using var factory = await CreateAsync();
        using var client = new AuthClient(factory);

        Assert.Equal(1, (await GrantAsync(factory, "owner")).Code);
        Assert.Equal(0L, await client.RunSqlAsync("SELECT count(*) FROM auth.owner_grant"));
    }

    private async Task<ApiFactory> CreateAsync()
    {
        var factory = await postgres.CreateApiAsync();
        factory.UseGoogle();
        factory.Settings["Auth:SignUpEnabled"] = "false";

        return factory;
    }

    private static async Task<(int Code, string Output)> GrantAsync(ApiFactory factory, string email)
    {
        using var input = new StringReader(email);
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        var code = await OwnerCommands.GrantAsync(factory.Services, input, output);

        return (code, output.ToString().Trim());
    }

    private static async Task<(int Code, string Output)> ShowAsync(ApiFactory factory)
    {
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        var code = await OwnerCommands.ShowAsync(factory.Services, output);

        return (code, output.ToString().Trim());
    }
}
