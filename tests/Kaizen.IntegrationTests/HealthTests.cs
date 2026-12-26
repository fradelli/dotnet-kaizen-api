using System.Net;
using Testcontainers.PostgreSql;

namespace Kaizen.IntegrationTests;

public sealed class HealthTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder(PostgresFixture.Image).Build();

    public async ValueTask InitializeAsync() => await _database.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _database.DisposeAsync();

    /// <summary>
    /// Asks again for a while, as a deploy does. Under load the first connection can take longer than the two
    /// seconds of the check.
    /// </summary>
    internal static async Task<HttpResponseMessage> WaitUntilReadyAsync(HttpClient client)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

            if (response.StatusCode == HttpStatusCode.OK)
            {
                return response;
            }

            response.Dispose();
        }

        throw new InvalidOperationException("The API did not become ready.");
    }

    [Fact]
    public async Task Readiness_follows_the_database_and_liveness_does_not()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new ApiFactory();
        factory.Settings["Database:ConnectionString"] = _database.GetConnectionString();
        using var client = factory.CreateClient();

        using var ready = await WaitUntilReadyAsync(client);
        Assert.Equal("""{"status":"ok"}""", await ready.Content.ReadAsStringAsync(cancellationToken));

        await _database.StopAsync(cancellationToken);

        using var unavailable = await client.GetAsync("/health/ready", cancellationToken);
        await ErrorTests.AssertProblem(unavailable, HttpStatusCode.ServiceUnavailable, "service_unavailable");

        using var live = await client.GetAsync("/health/live", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }
}
