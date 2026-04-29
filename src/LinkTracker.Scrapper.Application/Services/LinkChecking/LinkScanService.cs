using System.Collections.Concurrent;
using LinkTracker.Scrapper.Application.Abstractions.Clients;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Configuration;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Application.Services.LinkChecking;

public class LinkScanService(
    ILinkRepository linkRepository,
    IEnumerable<ILinkChecker> linkCheckers,
    IOptions<SchedulerOptions> schedulerOptions,
    ILogger<LinkScanService> logger) : ILinkScanService
{
    public async Task<LinkScanBatch> ScanAsync(CancellationToken ct = default)
    {
        var options = schedulerOptions.Value;
        var links = await linkRepository.GetLinksToCheckAsync(options.BatchSize, ct);

        if (links.Count == 0)
        {
            return new([]);
        }

        var results = new ConcurrentBag<LinkScanItemResult>();
        var chunkCount = Math.Min(options.MaxDegreeOfParallelism, links.Count);
        var chunks = Chunk(links, chunkCount);

        await Task.WhenAll(chunks.Select(chunk => ProcessChunkAsync(chunk, results, ct)));

        return new(results.ToList());
    }

    private async Task ProcessChunkAsync(
        IReadOnlyList<(TrackedLink Link, IReadOnlyList<long> ChatIds)> chunk,
        ConcurrentBag<LinkScanItemResult> results,
        CancellationToken ct)
    {
        foreach (var (link, chatIds) in chunk)
        {
            var checker = linkCheckers.FirstOrDefault(c => c.CanHandle(link.Url));

            if (checker is null)
            {
                logger.LogCritical("No link checker found for URL {Url}", link.Url);
                continue;
            }

            try
            {
                if (link.LastUpdatedAt is null)
                {
                    logger.LogInformation("First check for {Url}, recording baseline", link.Url);
                    results.Add(new(
                        link.Id,
                        link.Url,
                        chatIds,
                        LinkScanOutcomeKind.Baseline,
                        DateTime.UtcNow,
                        [],
                        null));
                    continue;
                }

                var since = link.LastUpdatedAt.Value;
                var result = await checker.GetUpdatesAsync(link.Url, since, ct);

                if (result.IsFailure)
                {
                    logger.LogWarning("Failed to check link {Url}: {Error}",
                        link.Url, string.Join("; ", result.Error));
                    results.Add(new(
                        link.Id,
                        link.Url,
                        chatIds,
                        LinkScanOutcomeKind.Failed,
                        since,
                        [],
                        result.Error.First()));
                    continue;
                }

                var updates = result.Value;

                if (updates.Count == 0)
                {
                    logger.LogDebug("No updates for {Url}", link.Url);
                    results.Add(new(
                        link.Id,
                        link.Url,
                        chatIds,
                        LinkScanOutcomeKind.NoUpdates,
                        since,
                        [],
                        null));
                    continue;
                }

                var latestUpdate = updates.Max(u => u.CreatedAt);
                results.Add(new(
                    link.Id,
                    link.Url,
                    chatIds,
                    LinkScanOutcomeKind.Updated,
                    latestUpdate,
                    updates,
                    null));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected error processing {Url}", link.Url);
                results.Add(new(
                    link.Id,
                    link.Url,
                    chatIds,
                    LinkScanOutcomeKind.Failed,
                    link.LastUpdatedAt ?? DateTime.UtcNow,
                    [],
                    Error.Failure("processing.error", $"Произошла неожиданная ошибка при проверке ссылки {link.Url}").First()));
            }
        }
    }

    private static List<List<T>> Chunk<T>(IReadOnlyList<T> source, int chunkCount)
    {
        var chunks = new List<List<T>>(chunkCount);
        for (var i = 0; i < chunkCount; i++)
        {
            chunks.Add(new());
        }

        for (var i = 0; i < source.Count; i++)
        {
            chunks[i % chunkCount].Add(source[i]);
        }

        return chunks;
    }
}
