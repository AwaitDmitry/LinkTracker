using System.Transactions;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Application.Services.LinkChecking;

public class LinkCheckCompletionService(
    ILinkRepository linkRepository,
    IOutboxRepository outboxRepository) : ILinkCheckCompletionService
{
    public async Task WriteResultsAsync(
        LinkScanBatch batch,
        IReadOnlyCollection<OutboxMessage> outboxMessages,
        CancellationToken ct = default)
    {
        if (batch.Items.Count == 0 && outboxMessages.Count == 0)
        {
            return;
        }

        using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

        foreach (var item in batch.Items)
        {
            await linkRepository.UpdateLastCheckedAsync(item.LinkId, item.LastUpdatedAt, ct);
        }

        if (outboxMessages.Count > 0)
        {
            await outboxRepository.AddRangeAsync(outboxMessages, ct);
        }

        scope.Complete();
    }
}
