using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Auth;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Kaizen.Infrastructure.Email;

internal sealed class SmtpLinkSender(
    IHostEnvironment environment,
    IOptions<AuthOptions> auth,
    IOptions<EmailOptions> smtp) : ILinkSender
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(15);

    public async Task SendAsync(
        ChallengePurpose purpose,
        string email,
        string token,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);

        var options = smtp.Value;
        using var message = CreateMessage(purpose, email, token);
        using var client = new SmtpClient();

        await client.ConnectAsync(options.Host, options.Port, GetSecurity(options.Port), timeout.Token);

        if (options.User.Length > 0)
        {
            await client.AuthenticateAsync(options.User, options.Password, timeout.Token);
        }

        await client.SendAsync(new SendRequest(message), timeout.Token);
        await client.DisconnectAsync(quit: true, timeout.Token);
    }

    private MimeMessage CreateMessage(ChallengePurpose purpose, string email, string token)
    {
        var (path, subject, action) = purpose switch
        {
            ChallengePurpose.SignIn => ("/sign-in/magic-link", "Seu link para entrar no Kaizen", "Entrar no Kaizen"),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unknown purpose."),
        };

        // The browser sends no fragment to a server, so the token stays out of every access log.
        // It has only letters, digits, "-", and "_", so the link needs no escape in HTML.
        var link = $"{auth.Value.AppOrigin}{path}#token={token}";
        var minutes = AuthChallenge.Lifetime.TotalMinutes;
        var message = new MimeMessage { Subject = subject };
        message.From.Add(new MailboxAddress("Kaizen", smtp.Value.FromAddress));
        message.To.Add(new MailboxAddress(string.Empty, email));
        message.Body = new BodyBuilder
        {
            TextBody = $"""
                {action}:

                {link}

                O link vale por {minutes} minutos e funciona uma única vez.

                Se você não pediu este link, ignore este e-mail.
                """,
            HtmlBody = $"""
                <p><a href="{link}">{action}</a></p>
                <p>O link vale por {minutes} minutos e funciona uma única vez.</p>
                <p>Se você não pediu este link, ignore este e-mail.</p>
                """,
        }.ToMessageBody();

        return message;
    }

    /// <summary>Only the local inbox accepts a connection without TLS.</summary>
    private SecureSocketOptions GetSecurity(int port)
    {
        const int implicitTlsPort = 465;

        if (environment.IsDevelopment())
        {
            return SecureSocketOptions.StartTlsWhenAvailable;
        }

        return port == implicitTlsPort ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
    }
}
