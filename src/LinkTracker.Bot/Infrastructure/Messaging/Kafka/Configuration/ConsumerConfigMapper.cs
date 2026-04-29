using Confluent.Kafka;
using LinkTracker.Bot.Configuration;

namespace LinkTracker.Bot.Infrastructure.Messaging.Kafka.Configuration;

public static class ConsumerConfigMapper
{
    public static ConsumerConfig FromOptions(KafkaConsumerOptions options)
    {
        return new ConsumerConfig
        {
            BootstrapServers = options.BootstrapServers,
            GroupId = options.GroupId,
            ClientId = options.ClientId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false,
            AllowAutoCreateTopics = false,
        };
    }
}
