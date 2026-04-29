using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Helpers;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot;

public class SyncNotificationSender(IBotClient botClient) : INotificationSender
{
    public async Task<UnitResult<Failure>> SendUpdatesAsync(
        long linkId,
        Uri url,
        IReadOnlyList<long> chatIds,
        IReadOnlyList<LinkUpdateInfo> updates,
        CancellationToken ct = default)
    {
        if (updates.Count == 0)
        {
            return UnitResult.Success<Failure>();
        }

        var sortedUpdates = updates
            .OrderBy(u => u.CreatedAt)
            .ToList();

        var errors = new List<Error>(sortedUpdates.Count);

        for (var i = 0; i < sortedUpdates.Count; i++)
        {
            var linkUpdate = CreateUpdateNotification(linkId, url, chatIds, sortedUpdates[i]);

            var result = await botClient.SendUpdateAsync(linkUpdate, ct);
            if (result.IsFailure)
            {
                errors.AddRange(result.Error);
            }
        }

        return errors.Count > 0
            ? UnitResult.Failure(new Failure(errors))
            : UnitResult.Success<Failure>();
    }

    public async Task<UnitResult<Failure>> SendErrorReportAsync(
        long linkId,
        long chatId,
        Uri url,
        Error error,
        CancellationToken ct = default)
    {
        var linkUpdate = CreateErrorNotification(linkId, chatId, url, error);

        return await botClient.SendUpdateAsync(linkUpdate, ct);
    }

    private static LinkUpdate CreateUpdateNotification(
        long linkId,
        Uri url,
        IReadOnlyList<long> chatIds,
        LinkUpdateInfo update)
    {
        var description = UpdateFormatter.FormatUpdateDescription(update);
        return new LinkUpdate(linkId, url, description, chatIds);
    }

    private static LinkUpdate CreateErrorNotification(
        long linkId,
        long chatId,
        Uri url,
        Error error)
    {
        var description = UpdateFormatter.FormatErrorUpdateDescription(error);
        return new LinkUpdate(linkId, url, description, [chatId]);
    }
}
