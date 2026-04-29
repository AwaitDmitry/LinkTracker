namespace LinkTracker.Bot.Configuration;

public class ScrapperClientOptions
{
    public const string SectionName = "ScrapperClient";

    public string BaseUrl { get; set; } = string.Empty;

    public TransportMode TransportMode { get; set; } = TransportMode.Stub;

    public string SecretToken { get; set; } = string.Empty;
}
