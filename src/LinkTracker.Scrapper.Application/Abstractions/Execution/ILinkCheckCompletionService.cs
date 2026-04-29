using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface ILinkCheckCompletionService
{
    Task WriteResultsAsync(
        LinkScanBatch batch,
        IReadOnlyCollection<OutboxMessage> outboxMessages,
        CancellationToken ct = default);
}
