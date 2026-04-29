using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Configuration;

public class KafkaProducerOptions
{
    public const string SectionName = "Messaging:Kafka";

    [Required]
    public string BootstrapServers { get; set; } = string.Empty;

    [Required]
    public string Topic { get; set; } = string.Empty;

    public string ClientId { get; set; } = "linktracker.scrapper";

    [Range(1, int.MaxValue)]
    public int MessageTimeoutMs { get; set; } = 10000;
}
