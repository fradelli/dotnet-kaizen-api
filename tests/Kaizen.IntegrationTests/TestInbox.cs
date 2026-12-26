using System.Threading.Channels;
using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;

namespace Kaizen.IntegrationTests;

public sealed record SentLink(ChallengePurpose Purpose, string Email, string Token, LinkLanguage Language);

/// <summary>Receives the links instead of an SMTP server.</summary>
public sealed class TestInbox : ILinkSender
{
    private readonly Channel<SentLink> _links = Channel.CreateUnbounded<SentLink>();

    /// <summary>The link still arrives here, so a test knows when the failed delivery ran.</summary>
    public bool IsDown { get; set; }

    public async Task SendAsync(
        ChallengePurpose purpose,
        string email,
        string token,
        LinkLanguage language,
        CancellationToken cancellationToken)
    {
        var fails = IsDown;
        await _links.Writer.WriteAsync(new SentLink(purpose, email, token, language), cancellationToken);

        if (fails)
        {
            throw new InvalidOperationException($"Could not deliver {token} to {email}.");
        }
    }

    /// <summary>Waits for the next link, because a background worker sends it.</summary>
    public async Task<SentLink> ReadAsync()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        return await _links.Reader.ReadAsync(timeout.Token);
    }
}
