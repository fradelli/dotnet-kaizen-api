using Kaizen.Api.Http;
using Kaizen.Infrastructure.Persistence;

namespace Kaizen.UnitTests;

public sealed class OptionsValidatorTests
{
    [Theory]
    [InlineData("")]
    [InlineData("Host=db;Password=top-secret")]
    [InlineData("top-secret")]
    public void Database_failure_names_the_variable_and_hides_the_value(string connectionString)
    {
        var result = new DatabaseOptionsValidator()
            .Validate(null, new DatabaseOptions { ConnectionString = connectionString });

        Assert.True(result.Failed);
        Assert.Contains("Database__ConnectionString", result.FailureMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Migration_failure_names_its_own_variable_and_hides_the_value()
    {
        var result = new DatabaseMigrationOptionsValidator()
            .Validate(null, new DatabaseMigrationOptions { MigrationConnectionString = "top-secret" });

        Assert.Contains("Database__MigrationConnectionString", result.FailureMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret", result.FailureMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("172.20.0.0/16", true)]
    [InlineData("fd00::/8", true)]
    [InlineData("172.20.0.0", false)]
    [InlineData("0.0.0.0/0", false)]
    [InlineData("proxy", false)]
    public void Trusted_network_must_be_a_limited_network(string network, bool valid)
    {
        var result = new ProxyOptionsValidator().Validate(null, new ProxyOptions { TrustedNetworks = [network] });

        Assert.Equal(valid, result.Succeeded);
    }
}
