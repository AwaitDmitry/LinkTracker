using System.Text.Json;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Helpers;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Shared.Contracts;

namespace LinkTracker.Scrapper.Application.Services.OutBoxDispatching;

public class OutboxMessageFactory(TimeProvider timeProvider) : IOutboxMessageFactory
{
    private const string IdempotencyHeaderName = "idempotency-key";
    private const string CreatedAtHeaderName = "created-at";
    private const string MessageTypeHeaderName = "message-type";
    private const string LinkUpdatedMessageType = "link-updated";

    /// <summary>
    /// Создание сообщений, которые отправятся в кафку.
    /// </summary>
    /// <remarks>
    /// Дробит сообщения и по Updates и по chatId.
    /// </remarks>
    public IReadOnlyCollection<OutboxMessage> CreateMessages(LinkScanBatch batch)
    {
        if (batch.Items.Count == 0)
        {
            return [];
        }

        var messages = new List<OutboxMessage>();

        foreach (var item in batch.Items)
        {
            switch (item.OutcomeKind)
            {
                case LinkScanOutcomeKind.Updated:
                    messages.AddRange(CreateUpdateMessages(item));
                    break;

                case LinkScanOutcomeKind.Failed:
                    messages.AddRange(CreateErrorMessages(item));
                    break;

                case LinkScanOutcomeKind.Baseline:
                case LinkScanOutcomeKind.NoUpdates:
                    break;

                default:
                    throw new InvalidOperationException($"Unsupported state of link: {item.OutcomeKind}");
            }
        }

        return messages;
    }

    private IReadOnlyCollection<OutboxMessage> CreateUpdateMessages(LinkScanItemResult item)
    {
        var messages = new List<OutboxMessage>(item.Updates.Count * item.ChatIds.Count);
        var sortedUpdates = item.Updates
            .OrderBy(update => update.CreatedAt)
            .ToList();

        foreach (var update in sortedUpdates)
        {
            var description = UpdateFormatter.FormatUpdateDescription(update);

            foreach (var chatId in item.ChatIds)
            {
                var notification = new LinkUpdate(item.LinkId, item.Url, description, [chatId]);
                messages.Add(CreateMessage(item.LinkId, notification));
            }
        }

        return messages;
    }

    private IReadOnlyCollection<OutboxMessage> CreateErrorMessages(LinkScanItemResult item)
    {
        var error = item.Error ?? throw new InvalidOperationException("Can`t take error from failed scan result");
        var description = UpdateFormatter.FormatErrorUpdateDescription(error);
        var messages = new List<OutboxMessage>(item.ChatIds.Count);

        foreach (var chatId in item.ChatIds)
        {
            var notification = new LinkUpdate(item.LinkId, item.Url, description, [chatId]);
            messages.Add(CreateMessage(item.LinkId, notification));
        }

        return messages;
    }

    private OutboxMessage CreateMessage(long linkId, LinkUpdate notification)
    {
        var idempotencyKey = Guid.NewGuid();
        var createdAt = timeProvider.GetUtcNow();

        return new OutboxMessage
        {
            IdempotencyKey = idempotencyKey,
            LinkId = linkId,
            CreatedAt = createdAt,
            NextAttemptAt = createdAt,
            EventType = OutboxEventType.LinkUpdated,
            RetryCount = 0,
            Status = OutboxMessageStatus.Created,
            Payload = JsonSerializer.Serialize(notification),
            ErrorMessages = [],
            Headers =
            [
                $"{IdempotencyHeaderName}_{idempotencyKey}",
                $"{CreatedAtHeaderName}_{createdAt:O}",
                $"{MessageTypeHeaderName}_{LinkUpdatedMessageType}",
            ],
        };
    }
}
