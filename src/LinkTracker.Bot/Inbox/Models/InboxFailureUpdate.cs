namespace LinkTracker.Bot.Inbox.Models;

public record InboxFailureUpdate(
    long MessageId,
    string ErrorMessage,
    DateTimeOffset? NextAttemptAt,
    InboxMessageStatus Status);
