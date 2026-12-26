using Kaizen.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace Kaizen.IntegrationTests;

public sealed class StartupTests
{
    [Theory]
    [InlineData("Database:ConnectionString", null, "Database__ConnectionString")]
    [InlineData("Database:ConnectionString", "top-secret", "Database__ConnectionString")]
    [InlineData("Auth:AppOrigin", null, "Auth__AppOrigin")]
    [InlineData("Auth:AppOrigin", "http://top-secret", "Auth__AppOrigin")]
    [InlineData("Auth:RateLimitSecret", null, "Auth__RateLimitSecret")]
    [InlineData("Auth:RateLimitSecret", "top-secret", "Auth__RateLimitSecret")]
    [InlineData("Auth:Limits:RequestLinkPerEmail:Permits", "0", "Auth__Limits__RequestLinkPerEmail")]
    [InlineData("Auth:Google:ClientSecret", "top-secret", "Auth__Google__ClientSecret")]
    [InlineData("Auth:Google:ClientId", "top-secret", "Auth__KeysDirectory")]
    [InlineData("Email:Host", null, "Email__Host")]
    [InlineData("Email:FromAddress", null, "Email__FromAddress")]
    [InlineData("Email:Password", "top-secret", "Email__Password")]
    [InlineData("Proxy:TrustedNetworks:0", "top-secret", "Proxy__TrustedNetworks__0")]
    public void Wrong_setting_stops_the_startup_and_is_named(string key, string? value, string variable)
    {
        using var factory = new ApiFactory();
        factory.Settings.Remove(key);

        if (value is not null)
        {
            factory.Settings[key] = value;
        }

        var exception = Assert.Throws<OptionsValidationException>(factory.CreateClient);

        Assert.Contains(variable, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_the_migrate_command_needs_the_migration_role()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => DatabaseMigrator.MigrateAsync(factory.Services, TestContext.Current.CancellationToken));

        Assert.Contains("Database__MigrationConnectionString", exception.Message, StringComparison.Ordinal);
    }
}
