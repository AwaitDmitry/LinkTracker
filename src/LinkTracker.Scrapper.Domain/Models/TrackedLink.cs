namespace LinkTracker.Scrapper.Domain.Models;

public class TrackedLink
{
    public long Id { get; set; }

    public Uri Url { get; set; } = null!;

    public IReadOnlyList<string> Tags { get; set; } = [];

    public DateTime LastCheckedAt { get; set; }

    public DateTime? LastUpdatedAt { get; set; }
}
