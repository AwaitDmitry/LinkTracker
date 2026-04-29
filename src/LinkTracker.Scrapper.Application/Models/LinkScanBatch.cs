namespace LinkTracker.Scrapper.Application.Models;

public record LinkScanBatch(IReadOnlyList<LinkScanItemResult> Items)
{
    public int ProcessedLinksCount => Items.Count;
    public int LinksWithUpdatesCount => Items.Count(item => item.OutcomeKind == LinkScanOutcomeKind.Updated);
    public int LinksWithErrorsCount => Items.Count(item => item.OutcomeKind == LinkScanOutcomeKind.Failed);
}
