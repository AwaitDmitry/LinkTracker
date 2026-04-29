using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface IOutboxMessageFactory
{
    IReadOnlyCollection<OutboxMessage> CreateMessages(LinkScanBatch batch);
}
