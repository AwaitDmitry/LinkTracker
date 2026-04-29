using LinkTracker.Bot.Inbox.Models;

namespace LinkTracker.Bot.Repositories;

public interface IInboxRepository
{
    Task AddAsync(InboxMessage message, CancellationToken ct = default);

    Task<bool> ExistsByIdempotencyKeyAsync(Guid idempotencyKey, CancellationToken ct = default);

    Task<IReadOnlyList<InboxMessage>> GetPendingMessagesAsync(
        int batchSize,
        DateTimeOffset availableBefore,
        CancellationToken ct = default);

    Task<IReadOnlyList<InboxMessage>> GetPendingDlqMessagesAsync(
        int batchSize,
        CancellationToken ct = default);

    Task CompleteBatchAsync(
        IReadOnlyCollection<long> processedMessageIds,
        IReadOnlyCollection<InboxFailureUpdate> failedMessages,
        DateTimeOffset completedAt,
        CancellationToken ct = default);

    Task MarkDlqPublishedAsync(long messageId, DateTimeOffset publishedAt, CancellationToken ct = default);

    Task<InboxMessage?> GetByIdAsync(long id, CancellationToken ct = default);
}
