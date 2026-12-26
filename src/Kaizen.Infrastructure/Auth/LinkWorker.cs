using System.Threading.Channels;
using Kaizen.Application.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kaizen.Infrastructure.Auth;

/// <summary>
/// Runs the link requests one by one, in order, so the newest link is the one that works.
/// The requests live in memory: a crash loses the ones that wait, and the person asks again.
/// </summary>
internal sealed partial class LinkWorker(IServiceScopeFactory scopes, ILogger<LinkWorker> logger)
    : BackgroundService, ILinkRequests
{
    private const int Capacity = 1000;

    private readonly Channel<LinkRequest> _requests = Channel.CreateBounded<LinkRequest>(Capacity);

    public bool TryAdd(LinkRequest request) => _requests.Writer.TryWrite(request);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // The requests that already wait are sent before the process ends.
        _requests.Writer.TryComplete();

        if (ExecuteTask is { } execution)
        {
            await execution.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in _requests.Reader.ReadAllAsync(stoppingToken))
        {
            await SendAsync(request, stoppingToken);
        }
    }

    private async Task SendAsync(LinkRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SendLink>().ExecuteAsync(request, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The message can hold the email, so only the type is logged.
            LogFailure(exception.GetType().FullName);
        }
    }

    [LoggerMessage(EventName = "link_not_sent", Level = LogLevel.Error, Message = "Link was not sent: {ExceptionType}")]
    private partial void LogFailure(string? exceptionType);
}
