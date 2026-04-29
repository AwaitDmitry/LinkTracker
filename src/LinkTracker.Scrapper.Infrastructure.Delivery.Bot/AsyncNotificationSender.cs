using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Abstractions.Messaging;
using LinkTracker.Scrapper.Application.Helpers;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Error = LinkTracker.Shared.Errors.Error;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot;

/// <summary>
/// Прямая отправка сообщения в брокер сообщений.
/// </summary>
public class AsyncNotificationSender(ILinkUpdatePublisher linkUpdatePublisher) : INotificationSender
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
            var notification = CreateUpdateNotification(linkId, url, chatIds, sortedUpdates[i]);
            var request = CreatePublishRequest(notification);
            var sendResult = await linkUpdatePublisher.PublishAsync(request, ct);

            if (sendResult.IsFailure)
            {
                errors.AddRange(sendResult.Error);
            }
        }

        return errors.Count > 0
            ? UnitResult.Failure(new Failure(errors))
            : UnitResult.Success<Failure>();
    }

    public Task<UnitResult<Failure>> SendErrorReportAsync(
        long linkId,
        long chatId,
        Uri url,
        Error error,
        CancellationToken ct = default)
    {
        var notification = CreateErrorNotification(linkId, chatId, url, error);
        var request = CreatePublishRequest(notification);

        return linkUpdatePublisher.PublishAsync(request, ct);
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

    private static LinkUpdatePublishRequest CreatePublishRequest(LinkUpdate notification)
    {
        return new LinkUpdatePublishRequest(
            notification,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);
    }
}
