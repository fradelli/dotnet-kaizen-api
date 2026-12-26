using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kaizen.IntegrationTests;

/// <summary>Runs the API in memory. Port 1 refuses connections, so the database is down by default.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=kaizen;Username=kaizen;Password=top-secret";

    public const string AppOrigin = "https://app.example.com";

    public Dictionary<string, string> Settings { get; } = new()
    {
        ["Auth:AppOrigin"] = AppOrigin,
        ["Database:ConnectionString"] = UnreachableDatabase,
    };

    public TestClock Clock { get; } = new();

    public ConcurrentQueue<string> Logs { get; } = new();

    /// <summary>The address that the API sees as its caller. The test server has none.</summary>
    public System.Net.IPAddress? CallerAddress { get; init; }

    /// <summary>Every request comes from the application, unless the test changes the header.</summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Add("Origin", AppOrigin);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Staging");

        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IStartupFilter>(new CallerAddressFilter(CallerAddress));
            services.AddSingleton<ILoggerProvider>(new LogCollector(Logs));
        });
    }
}
