using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Infrastructure.ExternalSources.Configuration;

public class ExternalApiSettings
{
    public const string SectionName = "ExternalApi";

    public GitHubSettings GitHub { get; set; } = new();

    public StackExchangeSettings StackExchange { get; set; } = new();
}

public class GitHubSettings
{
    public string Token { get; set; } = string.Empty;

    [Range(1, 100, ErrorMessage = "RecentUpdatesLimit должен быть от 1 до 100")]
    public int RecentUpdatesLimit { get; set; } = 10;
}

public class StackExchangeSettings
{
    public string Key { get; set; } = string.Empty;
}
