using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Application.Abstractions.Repositories;

public interface IOutboxRepository
{
    Task AddRangeAsync(
        IReadOnlyCollection<OutboxMessage> messages,
        CancellationToken ct = default);

    Task<IReadOnlyList<OutboxMessage>> GetPendingMessagesAsync(
        int batchSize,
        DateTimeOffset availableBefore,
        CancellationToken ct = default);

    Task CompleteBatchAsync(
        IReadOnlyCollection<long> sentMessageIds,
        IReadOnlyCollection<OutboxFailureUpdate> failedMessages,
        DateTimeOffset completedAt,
        CancellationToken ct = default);
}
