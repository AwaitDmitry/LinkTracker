using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;

public class OutboxMessageEntity
{
    public long Id { get; set; }

    public Guid IdempotencyKey { get; set; }

    public long LinkId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset NextAttemptAt { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public OutboxEventType EventType { get; set; }

    public int RetryCount { get; set; }

    public OutboxMessageStatus Status { get; set; }

    public string Payload { get; set; } = string.Empty;

    public string[] ErrorMessages { get; set; } = [];

    public string[] Headers { get; set; } = [];
}
