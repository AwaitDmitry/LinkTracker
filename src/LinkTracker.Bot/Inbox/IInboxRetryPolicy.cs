namespace LinkTracker.Bot.Inbox;

public interface IInboxRetryPolicy
{
    bool CanRetry(int nextRetryCount);

    DateTimeOffset GetNextAttemptAt(int nextRetryCount, DateTimeOffset now);
}
