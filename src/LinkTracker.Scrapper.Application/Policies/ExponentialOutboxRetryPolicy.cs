using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Configuration;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Application.Policies;

public class ExponentialOutboxRetryPolicy(IOptions<OutboxDispatcherOptions> options) : IOutboxRetryPolicy
{
    public bool CanRetry(int nextRetryCount)
    {
        return nextRetryCount <= options.Value.MaxRetryCount;
    }

    public DateTimeOffset GetNextAttemptAt(int nextRetryCount, DateTimeOffset now)
    {
        var dispatcherOptions = options.Value;
        var retryCount = Math.Max(1, nextRetryCount);
        var exp = Math.Pow(2D, retryCount - 1);
        var delaySeconds = dispatcherOptions.BaseRetryDelaySeconds * exp;
        var truncatedDelay = Math.Min(delaySeconds, dispatcherOptions.MaxRetryDelaySeconds);

        return now.AddSeconds(truncatedDelay);
    }
}
