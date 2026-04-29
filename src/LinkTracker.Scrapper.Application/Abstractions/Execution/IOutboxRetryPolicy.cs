namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface IOutboxRetryPolicy
{
    bool CanRetry(int nextRetryCount);

    DateTimeOffset GetNextAttemptAt(int nextRetryCount, DateTimeOffset now);
}
