using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Bot.Configuration;

public class BotServiceDatabaseOptions
{
    public const string SectionName = "BotServiceDatabase";

    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    [Required]
    public string Schema { get; set; } = "bot";
}
