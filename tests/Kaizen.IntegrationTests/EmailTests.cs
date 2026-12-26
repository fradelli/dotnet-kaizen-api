using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Auth;
using Kaizen.Infrastructure.Email;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Kaizen.IntegrationTests;

public sealed class EmailTests
{
    [Fact]
    public async Task Link_arrives_by_smtp_in_its_language_with_the_token_in_the_fragment()
    {
        const int smtpPort = 1025;
        const int httpPort = 8025;
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ContainerBuilder("axllent/mailpit:v1.35.1")
            .WithPortBinding(smtpPort, assignRandomHostPort: true)
            .WithPortBinding(httpPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(httpPort)))
            .Build();
        await server.StartAsync(cancellationToken);

        var sender = new SmtpLinkSender(
            new LocalEnvironment(),
            Options.Create(new AuthOptions { AppOrigin = ApiFactory.AppOrigin }),
            Options.Create(new EmailOptions
            {
                Host = server.Hostname,
                Port = server.GetMappedPublicPort(smtpPort),
                FromAddress = "no-reply@example.com",
            }));
        await sender.SendAsync(ChallengePurpose.SignIn, "ana@example.com", "token-1_2", LinkLanguage.Portuguese, cancellationToken);

        using var http = new HttpClient
        {
            BaseAddress = new Uri($"http://{server.Hostname}:{server.GetMappedPublicPort(httpPort)}"),
        };
        var message = await http.GetFromJsonAsync<JsonElement>("/api/v1/message/latest", cancellationToken);
        const string link = "https://app.example.com/sign-in/magic-link#token=token-1_2";

        Assert.Equal("ana@example.com", message.GetProperty("To")[0].GetProperty("Address").GetString());
        Assert.Equal("Seu link para entrar no Kaizen", message.GetProperty("Subject").GetString());
        Assert.Contains(link, message.GetProperty("Text").GetString(), StringComparison.Ordinal);
        Assert.Contains("15 minutos e funciona uma única vez", message.GetProperty("Text").GetString(), StringComparison.Ordinal);
        Assert.Contains($"href=\"{link}\"", message.GetProperty("HTML").GetString(), StringComparison.Ordinal);

        await sender.SendAsync(
            ChallengePurpose.GoogleLink, "ana@example.com", "token-3", LinkLanguage.English, cancellationToken);
        var linking = await http.GetFromJsonAsync<JsonElement>("/api/v1/message/latest", cancellationToken);

        Assert.Equal("Confirm Google sign-in for your Kaizen account", linking.GetProperty("Subject").GetString());
        Assert.Contains(
            "https://app.example.com/sign-in/google#token=token-3",
            linking.GetProperty("Text").GetString(),
            StringComparison.Ordinal);
    }

    private sealed class LocalEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "Kaizen";

        public string ContentRootPath { get; set; } = string.Empty;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
