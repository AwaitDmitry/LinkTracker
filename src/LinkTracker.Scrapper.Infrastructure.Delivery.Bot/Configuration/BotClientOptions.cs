namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;

public class BotClientOptions
{
    public const string SectionName = "BotClient";

    public string BaseUrl { get; set; } = string.Empty;

    public TransportMode TransportMode { get; set; } = TransportMode.Stub;

    public string SecretToken { get; set; } = string.Empty;
}
