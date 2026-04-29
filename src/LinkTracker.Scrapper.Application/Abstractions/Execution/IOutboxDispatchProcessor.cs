namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface IOutboxDispatchProcessor
{
    Task DispatchPendingMessagesAsync(CancellationToken ct);
}
