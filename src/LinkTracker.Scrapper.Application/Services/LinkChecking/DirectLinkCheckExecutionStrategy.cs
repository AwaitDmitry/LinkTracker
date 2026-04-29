using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Models;
using Microsoft.Extensions.Logging;

namespace LinkTracker.Scrapper.Application.Services.LinkChecking;

public class DirectLinkCheckExecutionStrategy(
    ILinkCheckCompletionService linkCheckCompletionService,
    ILinkScanService linkScanService,
    INotificationSender notificationSender,
    ILogger<DirectLinkCheckExecutionStrategy> logger) : ILinkCheckExecutionStrategy
{
    public async Task<LinkCheckExecutionSummary> ExecuteAsync(CancellationToken ct = default)
    {
        var scanBatch = await linkScanService.ScanAsync(ct);

        if (scanBatch.Items.Count == 0)
        {
            return new LinkCheckExecutionSummary(0, 0, 0, 0);
        }

        await linkCheckCompletionService.WriteResultsAsync(scanBatch, [], ct);

        foreach (var item in scanBatch.Items.Where(item => item.OutcomeKind == LinkScanOutcomeKind.Updated))
        {
            var sendResult = await notificationSender.SendUpdatesAsync(
                item.LinkId,
                item.Url,
                item.ChatIds,
                item.Updates,
                ct);

            if (sendResult.IsFailure)
            {
                logger.LogError(
                    "Failed to send update for {Url}: {Error}",
                    item.Url,
                    string.Join("; ", sendResult.Error));
            }
        }

        foreach (var item in scanBatch.Items.Where(item => item.OutcomeKind == LinkScanOutcomeKind.Failed))
        {
            await SendErrorReportsAsync(item, ct);
        }

        return new LinkCheckExecutionSummary(
            scanBatch.ProcessedLinksCount,
            scanBatch.LinksWithUpdatesCount,
            scanBatch.LinksWithErrorsCount,
            0);
    }

    private async Task SendErrorReportsAsync(LinkScanItemResult item, CancellationToken ct)
    {
        var error = item.Error ?? throw new InvalidOperationException("Failed read error from LinkScanItemResult");

        foreach (var chatId in item.ChatIds)
        {
            var sendResult = await notificationSender.SendErrorReportAsync(
                item.LinkId,
                chatId,
                item.Url,
                error,
                ct);

            if (sendResult.IsFailure)
            {
                logger.LogWarning(
                    "Failed to send error message for {Url} to chat {ChatId}",
                    item.Url,
                    chatId);
            }
        }
    }
}
