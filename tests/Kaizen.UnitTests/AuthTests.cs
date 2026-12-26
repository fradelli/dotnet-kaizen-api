using Kaizen.Api.Auth;
using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Auth;
using Microsoft.AspNetCore.Http;

namespace Kaizen.UnitTests;

public sealed class AuthTests
{
    [Theory]
    [InlineData("Production", "__Host-kaizen_session=token; max-age=7776000; path=/; secure; samesite=lax; httponly")]
    [InlineData("Development", "kaizen_session=token; max-age=7776000; path=/; samesite=lax; httponly")]
    public void Cookie_lasts_90_days_and_hides_from_scripts(string environment, string expected)
    {
        var context = new DefaultHttpContext();
        new SessionCookie(new StubEnvironment(environment)).Write(context.Response, "token");

        Assert.Equal(expected, context.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public void Token_has_32_random_bytes_and_a_sha_256_hash()
    {
        var token = OpaqueToken.Create();

        Assert.Equal(43, token.Length);
        Assert.NotEqual(token, OpaqueToken.Create());
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", OpaqueToken.Hash("abc"));
    }

    [Theory]
    [InlineData("  Ana.Silva+Gym@Example.COM ", "ana.silva+gym@example.com")]
    [InlineData("ana@Bücher.example", "ana@xn--bcher-kva.example")]
    [InlineData("ana", null)]
    [InlineData("@example.com", null)]
    [InlineData("ana@", null)]
    [InlineData("ana@exa mple.com", null)]
    public void Email_has_one_stored_form(string email, string? expected) =>
        Assert.Equal(expected, EmailNormalizer.Normalize(email));

    [Theory]
    [InlineData("ana@gmail.com", true, null, true)]
    [InlineData("Ana@Gmail.com", true, null, true)]
    [InlineData("ana@gmail.com", false, null, false)]
    [InlineData("ana@example.com", true, null, false)]
    [InlineData("ana@example.com", true, "", false)]
    [InlineData("ana@example.com", true, "example.com", true)]
    [InlineData("ana@example.com", false, "example.com", false)]
    [InlineData("ana@notgmail.com", true, null, false)]
    public void Google_proves_only_a_mailbox_that_it_runs(string email, bool isVerified, string? domain, bool proves) =>
        Assert.Equal(proves, new GoogleIdentity("subject", email, isVerified, domain).ProvesMailbox);

    [Theory]
    [InlineData("Development", "http://localhost:3000", true)]
    [InlineData("Production", "https://app.example.com", true)]
    [InlineData("Production", "http://app.example.com", false)]
    [InlineData("Production", "https://app.example.com/", false)]
    [InlineData("Production", "app.example.com", false)]
    [InlineData("Production", "", false)]
    public void App_origin_must_fit_the_environment(string environment, string origin, bool valid)
    {
        var result = new AuthOptionsValidator(new StubEnvironment(environment))
            .Validate(null, new AuthOptions { AppOrigin = origin, RateLimitSecret = new string('a', 32) });

        Assert.Equal(valid, result.Succeeded);
    }
}
