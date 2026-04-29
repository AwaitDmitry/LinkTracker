namespace LinkTracker.Bot.Infrastructure.Messaging.Kafka.Models;

public record DlqModel(
    string Source,
    string Reason,
    string? ErrorMessage,
    string Payload,
    IReadOnlyDictionary<string, string> Headers,
    string? MessageKey,
    string? SourceTopic,
    int? SourcePartition,
    long? SourceOffset,
    Guid? IdempotencyKey,
    int? RetryCount,
    IReadOnlyCollection<string> ErrorMessages,
    DateTimeOffset PublishedAt);
