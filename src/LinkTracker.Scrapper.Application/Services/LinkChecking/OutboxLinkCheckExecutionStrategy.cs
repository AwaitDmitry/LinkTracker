using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Application.Services.LinkChecking;

public class OutboxLinkCheckExecutionStrategy(
    ILinkCheckCompletionService linkCheckCompletionService,
    ILinkScanService linkScanService,
    IOutboxMessageFactory outboxMessageFactory) : ILinkCheckExecutionStrategy
{
    public async Task<LinkCheckExecutionSummary> ExecuteAsync(CancellationToken ct = default)
    {
        var scanBatch = await linkScanService.ScanAsync(ct);

        if (scanBatch.Items.Count == 0)
        {
            return new LinkCheckExecutionSummary(0, 0, 0, 0);
        }

        var outboxMessages = outboxMessageFactory.CreateMessages(scanBatch);

        await linkCheckCompletionService.WriteResultsAsync(scanBatch, outboxMessages, ct);

        return new LinkCheckExecutionSummary(
            scanBatch.ProcessedLinksCount,
            scanBatch.LinksWithUpdatesCount,
            scanBatch.LinksWithErrorsCount,
            outboxMessages.Count);
    }
}
