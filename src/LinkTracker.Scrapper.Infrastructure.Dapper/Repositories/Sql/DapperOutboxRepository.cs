using Dapper;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Models;
using Npgsql;

namespace LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;

public class DapperOutboxRepository(NpgsqlDataSource dataSource) : IOutboxRepository
{
    public async Task AddRangeAsync(
        IReadOnlyCollection<OutboxMessage> messages,
        CancellationToken ct = default)
    {
        if (messages.Count == 0)
        {
            return;
        }

        var messageList = messages.ToList();
        var parameters = new DynamicParameters();
        var values = new List<string>(messageList.Count);

        for (var i = 0; i < messageList.Count; i++)
        {
            var message = messageList[i];
            var nextAttemptAt = message.NextAttemptAt == default ? message.CreatedAt : message.NextAttemptAt;

            values.Add(
                $"(@IdempotencyKey{i}, @LinkId{i}, @CreatedAt{i}, @NextAttemptAt{i}, @SentAt{i}, @EventType{i}, @RetryCount{i}, @Status{i}, @Payload{i}, @ErrorMessages{i}, @Headers{i})");

            parameters.Add($"IdempotencyKey{i}", message.IdempotencyKey);
            parameters.Add($"LinkId{i}", message.LinkId);
            parameters.Add($"CreatedAt{i}", message.CreatedAt);
            parameters.Add($"NextAttemptAt{i}", nextAttemptAt);
            parameters.Add($"SentAt{i}", message.SentAt);
            parameters.Add($"EventType{i}", (short)message.EventType);
            parameters.Add($"RetryCount{i}", message.RetryCount);
            parameters.Add($"Status{i}", (short)message.Status);
            parameters.Add($"Payload{i}", message.Payload);
            parameters.Add($"ErrorMessages{i}", message.ErrorMessages);
            parameters.Add($"Headers{i}", message.Headers);
        }

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var sql =
            $"""
             INSERT INTO outbox_messages
                 (idempotency_key, link_id, created_at, next_attempt_at, sent_at, event_type, retry_count, status, payload, error_messages, headers)
             VALUES
                 {string.Join(",\n    ", values)}
             """;

        await connection.ExecuteAsync(
            new CommandDefinition(sql, parameters, cancellationToken: ct));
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

        await using var connection = await dataSource.OpenConnectionAsync(ct);

        var rows = await connection.QueryAsync<OutboxMessageRow>(
            new CommandDefinition(
                """
                SELECT id, idempotency_key, link_id, created_at, next_attempt_at, sent_at, event_type, retry_count, status, payload, error_messages, headers
                FROM outbox_messages
                WHERE status = ANY(@Statuses)
                  AND next_attempt_at <= @AvailableBefore
                ORDER BY next_attempt_at, created_at, id
                LIMIT @BatchSize
                """,
                new
                {
                    AvailableBefore = availableBefore,
                    BatchSize = batchSize,
                    Statuses = new short[]
                    {
                        (short)OutboxMessageStatus.Created,
                        (short)OutboxMessageStatus.Failed,
                    },
                },
                cancellationToken: ct));

        return rows.Select(ToModel).ToList();
    }

    // потом надо разбить на несколько атомарных операций и оркестрировать на слое выше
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

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        if (sentMessageIds.Count > 0)
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    UPDATE outbox_messages
                    SET status = @Status,
                        sent_at = @SentAt
                    WHERE id = ANY(@SentMessageIds)
                    """,
                    new
                    {
                        SentMessageIds = sentMessageIds.ToArray(),
                        SentAt = completedAt,
                        Status = (short)OutboxMessageStatus.Sent,
                    },
                    transaction,
                    cancellationToken: ct));
        }

        var retryableFailures = failedMessages
            .Where(message => message.Status == OutboxMessageStatus.Failed)
            .ToArray();
        var exhaustedFailures = failedMessages
            .Where(message => message.Status == OutboxMessageStatus.Exhausted)
            .ToArray();

        if (retryableFailures.Length > 0)
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    UPDATE outbox_messages AS outbox
                    SET status = @Status,
                        sent_at = NULL,
                        next_attempt_at = failed_updates.next_attempt_at,
                        retry_count = outbox.retry_count + 1,
                        error_messages = array_append(
                            COALESCE(outbox.error_messages, ARRAY[]::TEXT[]), 
                            failed_updates.error_message
                        )
                    FROM unnest(
                        @MessageIds::bigint[], 
                        @NextAttemptAts::timestamptz[], 
                        @ErrorMessages::text[]
                    ) AS failed_updates(message_id, next_attempt_at, error_message)
                    WHERE outbox.id = failed_updates.message_id
                    """,
                    new
                    {
                        MessageIds = retryableFailures.Select(message => message.MessageId).ToArray(),
                        NextAttemptAts = retryableFailures
                            .Select(message => message.NextAttemptAt)
                            .ToArray(),
                        ErrorMessages = retryableFailures.Select(message => message.ErrorMessage).ToArray(),
                        Status = (short)OutboxMessageStatus.Failed,
                    },
                    transaction,
                    cancellationToken: ct));
        }

        if (exhaustedFailures.Length > 0)
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    UPDATE outbox_messages AS outbox
                    SET status = @Status,
                        sent_at = NULL,
                        retry_count = outbox.retry_count + 1,
                        error_messages = array_append(
                            COALESCE(outbox.error_messages, ARRAY[]::TEXT[]), 
                            exhausted_updates.error_message
                        )
                    FROM unnest(
                        @MessageIds::bigint[], 
                        @ErrorMessages::text[]
                    ) AS exhausted_updates(message_id, error_message)
                    WHERE outbox.id = exhausted_updates.message_id
                    """,
                    new
                    {
                        MessageIds = exhaustedFailures.Select(message => message.MessageId).ToArray(),
                        ErrorMessages = exhaustedFailures.Select(message => message.ErrorMessage).ToArray(),
                        Status = (short)OutboxMessageStatus.Exhausted,
                    },
                    transaction,
                    cancellationToken: ct));
        }

        await transaction.CommitAsync(ct);
    }

    private static OutboxMessage ToModel(OutboxMessageRow row)
    {
        return new OutboxMessage
        {
            Id = row.Id,
            IdempotencyKey = row.IdempotencyKey,
            LinkId = row.LinkId,
            CreatedAt = row.CreatedAt,
            NextAttemptAt = row.NextAttemptAt,
            SentAt = row.SentAt,
            EventType = (OutboxEventType)row.EventType,
            RetryCount = row.RetryCount,
            Status = (OutboxMessageStatus)row.Status,
            Payload = row.Payload,
            ErrorMessages = row.ErrorMessages,
            Headers = row.Headers,
        };
    }

    private class OutboxMessageRow
    {
        public long Id { get; set; }

        public Guid IdempotencyKey { get; set; }

        public long LinkId { get; set; }

        public DateTimeOffset CreatedAt { get; set; }

        public DateTimeOffset NextAttemptAt { get; set; }

        public DateTimeOffset? SentAt { get; set; }

        public short EventType { get; set; }

        public int RetryCount { get; set; }

        public short Status { get; set; }

        public string Payload { get; set; } = string.Empty;

        public string[] ErrorMessages { get; set; } = [];

        public string[] Headers { get; set; } = [];
    }
}
