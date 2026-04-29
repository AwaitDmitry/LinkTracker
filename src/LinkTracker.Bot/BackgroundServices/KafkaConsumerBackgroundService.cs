using LinkTracker.Bot.Inbox;

namespace LinkTracker.Bot.BackgroundServices;

public class KafkaConsumerBackgroundService(
    IKafkaInboxConsumer kafkaInboxConsumer,
    ILogger<KafkaConsumerBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        logger.LogInformation("Kafka inbox consumer background service started");

        await kafkaInboxConsumer.ConsumeAsync(ct);
    }
}
