using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Infrastructure.EF.Data;
using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;

public class EfOutboxRepository(AppDbContext context) : IOutboxRepository
{
    public async Task AddRangeAsync(
        IReadOnlyCollection<OutboxMessage> messages,
        CancellationToken ct = default)
    {
        if (messages.Count == 0)
        {
            return;
        }

        var entities = messages
            .Select(ToEntity)
            .ToList();

        context.OutboxMessages.AddRange(entities);
        await context.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OutboxMessage>> GetPendingMessagesAsync(
        int batchSize,
        DateTimeOffset availableBefore,
        CancellationToken ct = default)
    {
        if (batchSize <= 0)
        {
            return [];
        }

        var entities = await context.OutboxMessages
            .AsNoTracking()
            .Where(m =>
                (m.Status == OutboxMessageStatus.Created || m.Status == OutboxMessageStatus.Failed)
                && m.NextAttemptAt <= availableBefore)
            .OrderBy(m => m.NextAttemptAt)
            .ThenBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Take(batchSize)
            .ToListAsync(ct);

        return entities.Select(ToModel).ToList();
    }

    public async Task CompleteBatchAsync(
        IReadOnlyCollection<long> sentMessageIds,
        IReadOnlyCollection<OutboxFailureUpdate> failedMessages,
        DateTimeOffset completedAt,
        CancellationToken ct = default)
    {
        if (sentMessageIds.Count == 0 && failedMessages.Count == 0)
        {
            return;
        }

        var retryableFailures = failedMessages
            .Where(message => message.Status == OutboxMessageStatus.Failed)
            .ToArray();
        var exhaustedFailures = failedMessages
            .Where(message => message.Status == OutboxMessageStatus.Exhausted)
            .ToArray();

        var affectedIds = sentMessageIds
            .Concat(failedMessages.Select(message => message.MessageId))
            .Distinct()
            .ToArray();

        var entitiesById = await context.OutboxMessages
            .Where(message => affectedIds.Contains(message.Id))
            .ToDictionaryAsync(message => message.Id, ct);

        foreach (var sentMessageId in sentMessageIds)
        {
            if (!entitiesById.TryGetValue(sentMessageId, out var outboxMessageEntity))
            {
                continue;
            }

            outboxMessageEntity.Status = OutboxMessageStatus.Sent;
            outboxMessageEntity.SentAt = completedAt;
        }

        foreach (var retryableFailure in retryableFailures)
        {
            if (!entitiesById.TryGetValue(retryableFailure.MessageId, out var outboxMessageEntity))
            {
                continue;
            }

            outboxMessageEntity.Status = OutboxMessageStatus.Failed;
            outboxMessageEntity.SentAt = null;
            outboxMessageEntity.NextAttemptAt = (DateTimeOffset)retryableFailure.NextAttemptAt!;
            outboxMessageEntity.RetryCount++;
            outboxMessageEntity.ErrorMessages = AppendErrorMessage(outboxMessageEntity.ErrorMessages, retryableFailure.ErrorMessage);
        }

        foreach (var exhaustedFailure in exhaustedFailures)
        {
            if (!entitiesById.TryGetValue(exhaustedFailure.MessageId, out var entity))
            {
                continue;
            }

            entity.Status = OutboxMessageStatus.Exhausted;
            entity.SentAt = null;
            entity.RetryCount++;
            entity.ErrorMessages = AppendErrorMessage(entity.ErrorMessages, exhaustedFailure.ErrorMessage);
        }

        await context.SaveChangesAsync(ct);
    }

    private static OutboxMessageEntity ToEntity(OutboxMessage message)
    {
        return new OutboxMessageEntity
        {
            IdempotencyKey = message.IdempotencyKey,
            LinkId = message.LinkId,
            CreatedAt = message.CreatedAt,
            NextAttemptAt = message.NextAttemptAt,
            SentAt = message.SentAt,
            EventType = message.EventType,
            RetryCount = message.RetryCount,
            Status = message.Status,
            Payload = message.Payload,
            ErrorMessages = message.ErrorMessages.ToArray(),
            Headers = message.Headers.ToArray(),
        };
    }

    private static OutboxMessage ToModel(OutboxMessageEntity entity)
    {
        return new OutboxMessage
        {
            Id = entity.Id,
            IdempotencyKey = entity.IdempotencyKey,
            LinkId = entity.LinkId,
            CreatedAt = entity.CreatedAt,
            NextAttemptAt = entity.NextAttemptAt,
            SentAt = entity.SentAt,
            EventType = entity.EventType,
            RetryCount = entity.RetryCount,
            Status = entity.Status,
            Payload = entity.Payload,
            ErrorMessages = entity.ErrorMessages.ToArray(),
            Headers = entity.Headers.ToArray(),
        };
    }

    private static string[] AppendErrorMessage(IReadOnlyCollection<string>? existingMessages, string errorMessage)
    {
        return [.. (existingMessages ?? []), errorMessage];
    }
}
