using LinkTracker.Bot.Inbox.Models;

namespace LinkTracker.Bot.Data.Entities;

public class InboxMessageEntity
{
    public long Id { get; set; }

    public Guid IdempotencyKey { get; set; }

    public string? MessageKey { get; set; }

    public string? MessageType { get; set; }

    public string Payload { get; set; } = string.Empty;

    public string[] Headers { get; set; } = [];

    public string[] ErrorMessages { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset NextAttemptAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public DateTimeOffset? DlqPublishedAt { get; set; }

    public int RetryCount { get; set; }

    public InboxMessageStatus Status { get; set; }

    public string? SourceTopic { get; set; }

    public int? SourcePartition { get; set; }

    public long? SourceOffset { get; set; }
}
