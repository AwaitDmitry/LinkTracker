using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Bot.Configuration;

public class InboxDispatcherOptions
{
    public const string SectionName = "InboxDispatcher";

    [Range(1, int.MaxValue)]
    public int IntervalSeconds { get; set; } = 5;

    [Range(0, int.MaxValue)]
    public int InitialDelaySeconds { get; set; } = 5;

    [Range(1, int.MaxValue)]
    public int BatchSize { get; set; } = 50;

    [Range(1, int.MaxValue)]
    public int BaseRetryDelaySeconds { get; set; } = 5;

    [Range(1, int.MaxValue)]
    public int MaxRetryDelaySeconds { get; set; } = 300;

    [Range(0, int.MaxValue)]
    public int MaxRetryCount { get; set; } = 3;
}
