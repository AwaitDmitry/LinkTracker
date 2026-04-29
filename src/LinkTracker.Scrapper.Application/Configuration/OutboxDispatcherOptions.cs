using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Application.Configuration;

public class OutboxDispatcherOptions
{
    public const string SectionName = "OutboxDispatcher";

    [Range(1, int.MaxValue)]
    public int IntervalSeconds { get; set; } = 5;

    [Range(0, int.MaxValue)]
    public int InitialDelaySeconds { get; set; } = 30;

    [Range(1, int.MaxValue)]
    public int BatchSize { get; set; } = 10;

    [Range(1, int.MaxValue)]
    public int BaseRetryDelaySeconds { get; set; } = 5;

    [Range(1, int.MaxValue)]
    public int MaxRetryDelaySeconds { get; set; } = 300;

    [Range(0, int.MaxValue)]
    public int MaxRetryCount { get; set; } = 10;
}
