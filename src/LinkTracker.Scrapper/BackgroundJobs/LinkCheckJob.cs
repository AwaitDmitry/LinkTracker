using LinkTracker.Scrapper.Application.Abstractions.Execution;
using Quartz;

namespace LinkTracker.Scrapper.BackgroundJobs;

public class LinkCheckJob(
    ILinkCheckExecutionStrategy executionStrategy,
    ILogger<LinkCheckJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        logger.LogInformation("Link check job started.");

        var summary = await executionStrategy.ExecuteAsync(ct);

        logger.LogInformation(
            "Link check job finished. Checked links: {ProcessedLinks}, " +
            "Links with updates: {LinksWithUpdates}, " +
            "Links with errors: {LinksWithErrors}, " +
            "Outbox messages created: {OutboxMessagesCreated}",
            summary.ProcessedLinksCount,
            summary.LinksWithUpdatesCount,
            summary.LinksWithErrorsCount,
            summary.OutboxMessagesCreatedCount);
    }
}
