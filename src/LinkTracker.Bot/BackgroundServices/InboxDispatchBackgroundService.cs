using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Inbox;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.BackgroundServices;

public class InboxDispatchBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<InboxDispatcherOptions> dispatcherOptions,
    ILogger<InboxDispatchBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var options = dispatcherOptions.Value;
        var initialDelay = TimeSpan.FromSeconds(options.InitialDelaySeconds);
        var interval = TimeSpan.FromSeconds(options.IntervalSeconds);

        logger.LogInformation(
            "Inbox dispatcher started. Waiting initial delay: {InitialDelaySeconds}s, Interval: {IntervalSeconds}s",
            options.InitialDelaySeconds,
            options.IntervalSeconds);

        if (initialDelay > TimeSpan.Zero)
        {
            await Task.Delay(initialDelay, timeProvider, ct);
        }

        using var timer = new PeriodicTimer(interval, timeProvider);

        do
        {
            await RunIterationAsync(ct);
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task RunIterationAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IInboxDispatchProcessor>();

            var result = await processor.DispatchPendingMessagesAsync(ct);
            if (result.IsFailure)
            {
                logger.LogError(
                    "Inbox dispatch iteration failed. Errors: {Errors}",
                    string.Join("; ", result.Error.Select(error => error.Message)));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected inbox dispatch iteration failure");
        }
    }
}
