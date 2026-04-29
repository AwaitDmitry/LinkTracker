using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Configuration;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.BackgroundServices;

public class OutboxDispatchBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<OutboxDispatcherOptions> dispatcherOptions,
    ILogger<OutboxDispatchBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var options = dispatcherOptions.Value;
        var initialDelay = TimeSpan.FromSeconds(options.InitialDelaySeconds);
        var interval = TimeSpan.FromSeconds(options.IntervalSeconds);

        logger.LogInformation(
            "Outbox dispatcher started. Waiting initial delay: {InitialDelaySeconds}s, Interval: {IntervalSeconds}s",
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
            var processor = scope.ServiceProvider.GetRequiredService<IOutboxDispatchProcessor>();

            await processor.DispatchPendingMessagesAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected outbox dispatch iteration failure.");
        }
    }
}
