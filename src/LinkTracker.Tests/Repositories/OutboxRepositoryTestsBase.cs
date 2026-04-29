using Dapper;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories;

public abstract class OutboxRepositoryTestsBase : DatabaseTestBase
{
    protected OutboxRepositoryTestsBase(PostgresFixture fixture) : base(fixture)
    {
    }

    protected abstract IOutboxRepository CreateRepository();

    protected virtual void ClearCache()
    {
    }

    [Fact]
    public async Task AddRangeAsync_PersistsMessages()
    {
        var repo = CreateRepository();
        var messages = new[]
        {
            CreateMessage(createdAt: new DateTimeOffset(2026, 04, 26, 12, 00, 00, TimeSpan.Zero)),
            CreateMessage(createdAt: new DateTimeOffset(2026, 04, 26, 12, 01, 00, TimeSpan.Zero), status: OutboxMessageStatus.Failed),
        };

        await repo.AddRangeAsync(messages);

        ClearCache();

        var pending = await repo.GetPendingMessagesAsync(
            10,
            new DateTimeOffset(2026, 04, 26, 12, 10, 00, TimeSpan.Zero));
        var firstRow = await ReadRowByIdempotencyKeyAsync(messages[0].IdempotencyKey);
        var secondRow = await ReadRowByIdempotencyKeyAsync(messages[1].IdempotencyKey);

        Assert.Equal(2, pending.Count);
        Assert.Equal(messages[0].IdempotencyKey, pending[0].IdempotencyKey);
        Assert.Equal(messages[1].IdempotencyKey, pending[1].IdempotencyKey);
        Assert.All(messages, message => Assert.Contains(pending, p => p.IdempotencyKey == message.IdempotencyKey && p.Id > 0));
        Assert.Equal(messages[0].LinkId, firstRow.LinkId);
        Assert.Equal(messages[0].Payload, firstRow.Payload);
        Assert.Equal(messages[0].Headers, firstRow.Headers);
        Assert.Equal((short)messages[0].Status, firstRow.Status);
        Assert.Equal(messages[1].LinkId, secondRow.LinkId);
        Assert.Equal(messages[1].Payload, secondRow.Payload);
        Assert.Equal(messages[1].Headers, secondRow.Headers);
        Assert.Equal((short)messages[1].Status, secondRow.Status);
    }

    [Fact]
    public async Task GetPendingMessagesAsync_ReturnsOnlyCreatedAndFailedInOrder()
    {
        var repo = CreateRepository();
        var sentMessage = CreateMessage(
            createdAt: new DateTimeOffset(2026, 04, 26, 11, 59, 00, TimeSpan.Zero),
            status: OutboxMessageStatus.Sent,
            sentAt: new DateTimeOffset(2026, 04, 26, 12, 10, 00, TimeSpan.Zero));
        var failedMessage = CreateMessage(
            createdAt: new DateTimeOffset(2026, 04, 26, 12, 00, 00, TimeSpan.Zero),
            status: OutboxMessageStatus.Failed,
            nextAttemptAt: new DateTimeOffset(2026, 04, 26, 12, 00, 00, TimeSpan.Zero));
        var createdMessage = CreateMessage(
            createdAt: new DateTimeOffset(2026, 04, 26, 12, 01, 00, TimeSpan.Zero),
            status: OutboxMessageStatus.Created);
        var delayedFailedMessage = CreateMessage(
            createdAt: new DateTimeOffset(2026, 04, 26, 12, 02, 00, TimeSpan.Zero),
            status: OutboxMessageStatus.Failed,
            nextAttemptAt: new DateTimeOffset(2026, 04, 26, 12, 30, 00, TimeSpan.Zero));
        var exhaustedMessage = CreateMessage(
            createdAt: new DateTimeOffset(2026, 04, 26, 12, 03, 00, TimeSpan.Zero),
            status: OutboxMessageStatus.Exhausted);

        await repo.AddRangeAsync([createdMessage, sentMessage, failedMessage, delayedFailedMessage, exhaustedMessage]);

        ClearCache();

        var pending = await repo.GetPendingMessagesAsync(
            10,
            new DateTimeOffset(2026, 04, 26, 12, 05, 00, TimeSpan.Zero));

        Assert.Equal(2, pending.Count);
        Assert.Equal(failedMessage.IdempotencyKey, pending[0].IdempotencyKey);
        Assert.Equal(createdMessage.IdempotencyKey, pending[1].IdempotencyKey);
        Assert.DoesNotContain(pending, m => m.IdempotencyKey == sentMessage.IdempotencyKey);
        Assert.DoesNotContain(pending, m => m.IdempotencyKey == delayedFailedMessage.IdempotencyKey);
        Assert.DoesNotContain(pending, m => m.IdempotencyKey == exhaustedMessage.IdempotencyKey);
    }

    [Fact]
    public async Task CompleteBatchAsync_UpdatesSentMessagesStatusAndSentAt()
    {
        var repo = CreateRepository();
        var message = CreateMessage();
        var sentAt = new DateTimeOffset(2026, 04, 26, 13, 30, 00, TimeSpan.Zero);

        await repo.AddRangeAsync([message]);
        var inserted = await ReadRowByIdempotencyKeyAsync(message.IdempotencyKey);
        await repo.CompleteBatchAsync([inserted.Id], [], sentAt);

        var row = await ReadRowByIdAsync(inserted.Id);

        Assert.Equal((short)OutboxMessageStatus.Sent, row.Status);
        Assert.Equal(sentAt, row.SentAt);
    }

    [Fact]
    public async Task CompleteBatchAsync_UpdatesRetryableFailures()
    {
        var repo = CreateRepository();
        var message = CreateMessage(
            retryCount: 1,
            status: OutboxMessageStatus.Failed,
            errorMessages: ["existing-error"]);
        var nextAttemptAt = new DateTimeOffset(2026, 04, 26, 13, 45, 00, TimeSpan.Zero);

        await repo.AddRangeAsync([message]);
        var inserted = await ReadRowByIdempotencyKeyAsync(message.IdempotencyKey);
        await repo.CompleteBatchAsync(
            [],
            [new OutboxFailureUpdate(inserted.Id, "new-error", nextAttemptAt, OutboxMessageStatus.Failed)],
            new DateTimeOffset(2026, 04, 26, 13, 40, 00, TimeSpan.Zero));

        var row = await ReadRowByIdAsync(inserted.Id);

        Assert.Equal((short)OutboxMessageStatus.Failed, row.Status);
        Assert.Equal(2, row.RetryCount);
        Assert.Equal(["existing-error", "new-error"], row.ErrorMessages);
        Assert.Equal(nextAttemptAt, row.NextAttemptAt);
        Assert.Null(row.SentAt);
    }

    private async Task<OutboxMessageRow> ReadRowByIdAsync(long id)
    {
        await using var connection = await DataSource.OpenConnectionAsync();

        return await connection.QuerySingleAsync<OutboxMessageRow>(
            """
            SELECT id, idempotency_key, link_id, created_at, next_attempt_at, sent_at, event_type, retry_count, status, payload, error_messages, headers
            FROM outbox_messages
            WHERE id = @Id
            """,
            new { Id = id });
    }

    private async Task<OutboxMessageRow> ReadRowByIdempotencyKeyAsync(Guid idempotencyKey)
    {
        await using var connection = await DataSource.OpenConnectionAsync();

        return await connection.QuerySingleAsync<OutboxMessageRow>(
            """
            SELECT id, idempotency_key, link_id, created_at, next_attempt_at, sent_at, event_type, retry_count, status, payload, error_messages, headers
            FROM outbox_messages
            WHERE idempotency_key = @IdempotencyKey
            """,
            new { IdempotencyKey = idempotencyKey });
    }

    private static OutboxMessage CreateMessage(
        DateTimeOffset? createdAt = null,
        OutboxMessageStatus status = OutboxMessageStatus.Created,
        DateTimeOffset? nextAttemptAt = null,
        DateTimeOffset? sentAt = null,
        int retryCount = 0,
        string[]? errorMessages = null,
        string[]? headers = null)
    {
        var effectiveCreatedAt = createdAt ?? new DateTimeOffset(2026, 04, 26, 12, 00, 00, TimeSpan.Zero);

        return new OutboxMessage
        {
            IdempotencyKey = Guid.NewGuid(),
            LinkId = 42,
            CreatedAt = effectiveCreatedAt,
            NextAttemptAt = nextAttemptAt ?? effectiveCreatedAt,
            SentAt = sentAt,
            EventType = OutboxEventType.LinkUpdated,
            RetryCount = retryCount,
            Status = status,
            Payload = """{"id":42,"description":"payload"}""",
            ErrorMessages = errorMessages ?? [],
            Headers = headers ?? ["message-type_link-updated"],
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
