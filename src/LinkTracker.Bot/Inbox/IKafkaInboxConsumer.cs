namespace LinkTracker.Bot.Inbox;

public interface IKafkaInboxConsumer
{
    Task ConsumeAsync(CancellationToken ct = default);
}
