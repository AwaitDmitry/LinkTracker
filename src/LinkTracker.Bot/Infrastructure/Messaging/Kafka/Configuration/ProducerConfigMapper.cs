using Confluent.Kafka;
using LinkTracker.Bot.Configuration;

namespace LinkTracker.Bot.Infrastructure.Messaging.Kafka.Configuration;

public static class ProducerConfigMapper
{
    private const int NoLingerMs = 0;

    public static ProducerConfig FromOptions(KafkaDlqOptions options)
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
