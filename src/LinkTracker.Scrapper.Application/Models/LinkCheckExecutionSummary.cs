namespace LinkTracker.Scrapper.Application.Models;

public record LinkCheckExecutionSummary(
    int ProcessedLinksCount,
    int LinksWithUpdatesCount,
    int LinksWithErrorsCount,
    int OutboxMessagesCreatedCount);
