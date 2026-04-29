using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Application.Configuration;

public class SchedulerOptions
{
    public const string SectionName = "Scheduler";

    [Range(1, int.MaxValue)]
    public int IntervalSeconds { get; set; } = 60;

    [Range(1, int.MaxValue)]
    public int BatchSize { get; set; } = 100;

    [Range(1, int.MaxValue)]
    public int MaxDegreeOfParallelism { get; set; } = 4;
}
