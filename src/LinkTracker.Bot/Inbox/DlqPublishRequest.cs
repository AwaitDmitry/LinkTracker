namespace LinkTracker.Bot.Inbox;

public record DlqPublishRequest(
    string Source,
    string Reason,
    string Payload,
    IReadOnlyDictionary<string, string> Headers,
    string? ErrorMessage = null,
    string? MessageKey = null,
    string? SourceTopic = null,
    int? SourcePartition = null,
    long? SourceOffset = null,
    Guid? IdempotencyKey = null,
    int? RetryCount = null,
    IReadOnlyCollection<string>? ErrorMessages = null);
