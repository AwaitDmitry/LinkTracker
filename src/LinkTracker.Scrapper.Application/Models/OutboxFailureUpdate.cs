namespace LinkTracker.Scrapper.Application.Models;

public record OutboxFailureUpdate(
    long MessageId,
    string ErrorMessage,
    DateTimeOffset? NextAttemptAt,
    OutboxMessageStatus Status);
