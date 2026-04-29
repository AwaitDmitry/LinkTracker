using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Bot.Configuration;

public class KafkaConsumerOptions
{
    public const string SectionName = "Messaging:KafkaConsumer";

    public string BootstrapServers { get; set; } = string.Empty;

    public string Topic { get; set; } = string.Empty;

    public string GroupId { get; set; } = "linktracker.bot";

    public string ClientId { get; set; } = "linktracker.bot";

    [Range(1, int.MaxValue)]
    public int PollTimeoutMs { get; set; } = 1000;
}
