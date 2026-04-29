using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Bot.Configuration;

public class KafkaDlqOptions
{
    public const string SectionName = "Messaging:KafkaDlq";

    public string BootstrapServers { get; set; } = string.Empty;

    public string Topic { get; set; } = string.Empty;

    public string ClientId { get; set; } = "linktracker.bot.dlq";

    [Range(1, int.MaxValue)]
    public int MessageTimeoutMs { get; set; } = 10000;
}
