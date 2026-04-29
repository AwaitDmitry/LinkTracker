using LinkTracker.Bot.Data;
using LinkTracker.Bot.Data.Entities;
using LinkTracker.Bot.Inbox.Models;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Bot.Repositories.Orm;

public class EfInboxRepository(AppDbContext context) : IInboxRepository
{
    public async Task AddAsync(InboxMessage message, CancellationToken ct = default)
    {
        var entity = ToEntity(message);
        context.InboxMessages.Add(entity);
        await context.SaveChangesAsync(ct);

        message.Id = entity.Id;
    }

    public Task<bool> ExistsByIdempotencyKeyAsync(Guid idempotencyKey, CancellationToken ct = default)
    {
        return context.InboxMessages
            .AsNoTracking()
            .AnyAsync(message => message.IdempotencyKey == idempotencyKey, ct);
    }

    public async Task<IReadOnlyList<InboxMessage>> GetPendingMessagesAsync(
        int batchSize,
        DateTimeOffset availableBefore,
        CancellationToken ct = default)
    {
        if (batchSize <= 0)
        {
            return [];
        }

        var entities = await context.InboxMessages
            .AsNoTracking()
            .Where(message =>
                (message.Status == InboxMessageStatus.Created || message.Status == InboxMessageStatus.ProcessingFailed)
                && message.NextAttemptAt <= availableBefore)
            .OrderBy(message => message.NextAttemptAt)
            .ThenBy(message => message.CreatedAt)
            .ThenBy(message => message.Id)
            .Take(batchSize)
            .ToListAsync(ct);

        return entities.Select(ToModel).ToList();
    }

    public async Task<IReadOnlyList<InboxMessage>> GetPendingDlqMessagesAsync(
        int batchSize,
        CancellationToken ct = default)
    {
        if (batchSize <= 0)
        {
            return [];
        }

        var entities = await context.InboxMessages
            .AsNoTracking()
            .Where(message =>
                message.Status == InboxMessageStatus.Exhausted
                && message.DlqPublishedAt == null)
            .OrderBy(message => message.CreatedAt)
            .ThenBy(message => message.Id)
            .Take(batchSize)
            .ToListAsync(ct);

        return entities.Select(ToModel).ToList();
    }

    public async Task CompleteBatchAsync(
        IReadOnlyCollection<long> processedMessageIds,
        IReadOnlyCollection<InboxFailureUpdate> failedMessages,
        DateTimeOffset completedAt,
        CancellationToken ct = default)
    {
        if (processedMessageIds.Count == 0 && failedMessages.Count == 0)
        {
            return;
        }

        var affectedIds = processedMessageIds
            .Concat(failedMessages.Select(message => message.MessageId))
            .Distinct()
            .ToArray();

        var entitiesById = await context.InboxMessages
            .Where(message => affectedIds.Contains(message.Id))
            .ToDictionaryAsync(message => message.Id, ct);

        foreach (var processedMessageId in processedMessageIds)
        {
            if (!entitiesById.TryGetValue(processedMessageId, out var entity))
            {
                continue;
            }

            entity.Status = InboxMessageStatus.Processed;
            entity.ProcessedAt = completedAt;
        }

        var retryableFailures = failedMessages
            .Where(message => message.Status == InboxMessageStatus.ProcessingFailed)
            .ToArray();
        var exhaustedFailures = failedMessages
            .Where(message => message.Status == InboxMessageStatus.Exhausted)
            .ToArray();

        foreach (var retryableFailure in retryableFailures)
        {
            if (!entitiesById.TryGetValue(retryableFailure.MessageId, out var entity))
            {
                continue;
            }

            entity.Status = InboxMessageStatus.ProcessingFailed;
            entity.ProcessedAt = null;
            entity.NextAttemptAt = (DateTimeOffset)retryableFailure.NextAttemptAt!;
            entity.RetryCount++;
            entity.ErrorMessages = AppendErrorMessage(entity.ErrorMessages, retryableFailure.ErrorMessage);
        }

        foreach (var exhaustedFailure in exhaustedFailures)
        {
            if (!entitiesById.TryGetValue(exhaustedFailure.MessageId, out var entity))
            {
                continue;
            }

            entity.Status = InboxMessageStatus.Exhausted;
            entity.ProcessedAt = null;
            entity.RetryCount++;
            entity.ErrorMessages = AppendErrorMessage(entity.ErrorMessages, exhaustedFailure.ErrorMessage);
        }

        await context.SaveChangesAsync(ct);
    }

    public async Task MarkDlqPublishedAsync(long messageId, DateTimeOffset publishedAt, CancellationToken ct = default)
    {
        var entity = await context.InboxMessages
            .FirstOrDefaultAsync(message => message.Id == messageId, ct);

        if (entity is null)
        {
            return;
        }

        entity.Status = InboxMessageStatus.DlqPublished;
        entity.DlqPublishedAt = publishedAt;

        await context.SaveChangesAsync(ct);
    }

    public async Task<InboxMessage?> GetByIdAsync(long id, CancellationToken ct = default)
    {
        var entity = await context.InboxMessages
            .AsNoTracking()
            .FirstOrDefaultAsync(message => message.Id == id, ct);

        return entity is null ? null : ToModel(entity);
    }

    private static InboxMessageEntity ToEntity(InboxMessage message)
    {
        return new InboxMessageEntity
        {
            Id = message.Id,
            IdempotencyKey = message.IdempotencyKey,
            MessageKey = message.MessageKey,
            MessageType = message.MessageType,
            Payload = message.Payload,
            Headers = message.Headers.ToArray(),
            ErrorMessages = message.ErrorMessages.ToArray(),
            CreatedAt = message.CreatedAt,
            NextAttemptAt = message.NextAttemptAt,
            ProcessedAt = message.ProcessedAt,
            DlqPublishedAt = message.DlqPublishedAt,
            RetryCount = message.RetryCount,
            Status = message.Status,
            SourceTopic = message.SourceTopic,
            SourcePartition = message.SourcePartition,
            SourceOffset = message.SourceOffset,
        };
    }

    private static InboxMessage ToModel(InboxMessageEntity entity)
    {
        return new InboxMessage
        {
            Id = entity.Id,
            IdempotencyKey = entity.IdempotencyKey,
            MessageKey = entity.MessageKey,
            MessageType = entity.MessageType,
            Payload = entity.Payload,
            Headers = entity.Headers.ToArray(),
            ErrorMessages = entity.ErrorMessages.ToArray(),
            CreatedAt = entity.CreatedAt,
            NextAttemptAt = entity.NextAttemptAt,
            ProcessedAt = entity.ProcessedAt,
            DlqPublishedAt = entity.DlqPublishedAt,
            RetryCount = entity.RetryCount,
            Status = entity.Status,
            SourceTopic = entity.SourceTopic,
            SourcePartition = entity.SourcePartition,
            SourceOffset = entity.SourceOffset,
        };
    }

    private static string[] AppendErrorMessage(IReadOnlyCollection<string>? existingMessages, string errorMessage)
    {
        return [.. (existingMessages ?? []), errorMessage];
    }
}
