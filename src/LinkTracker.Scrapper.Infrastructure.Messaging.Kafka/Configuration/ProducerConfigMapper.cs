using Confluent.Kafka;

namespace LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Configuration;

public static class ProducerConfigMapper
{
    private const int NoLingerMs = 0;

    public static ProducerConfig FromOptions(KafkaProducerOptions options)
    {
        return new ProducerConfig
        {
            BootstrapServers = options.BootstrapServers,
            Acks = Acks.All,
            ClientId = options.ClientId,
            EnableIdempotence = true,
            LingerMs = NoLingerMs,
            MessageTimeoutMs = options.MessageTimeoutMs,
        };
    }
}
