using Confluent.Kafka;
using Confluent.Kafka.Admin;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Configuration;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Publishers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Infrastructure;

[Collection("Kafka")]
[Trait("Category", "Integration")]
public abstract class KafkaTestBase(KafkaFixture fixture) : IAsyncLifetime
{
    private IAdminClient _adminClient = null!;
    private IConsumer<string, string> _consumer = null!;
    private string _topicName = null!;

    public async Task InitializeAsync()
    {
        _topicName = $"linktracker-tests-{Guid.NewGuid():N}";

        _adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = fixture.BootstrapServers,
        }).Build();

        await _adminClient.CreateTopicsAsync(
        [
            new TopicSpecification
            {
                Name = _topicName,
                NumPartitions = 1,
                ReplicationFactor = 1,
            },
        ]);

        _consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = fixture.BootstrapServers,
            GroupId = $"linktracker-tests-consumer-{Guid.NewGuid():N}",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            AllowAutoCreateTopics = false,
        }).Build();

        _consumer.Assign(new TopicPartitionOffset(_topicName, new Partition(0), Offset.Beginning));
    }

    public async Task DisposeAsync()
    {
        _consumer.Close();
        _consumer.Dispose();

        try
        {
            await _adminClient.DeleteTopicsAsync([_topicName]);
        }
        catch
        {
            // ignored
        }

        _adminClient.Dispose();
    }

    private KafkaProducerOptions CreateProducerOptions()
    {
        return new KafkaProducerOptions
        {
            BootstrapServers = fixture.BootstrapServers,
            Topic = _topicName,
            ClientId = $"linktracker-tests-{Guid.NewGuid():N}",
            MessageTimeoutMs = 10000,
        };
    }

    protected IProducer<string, string> CreateProducer()
    {
        var options = CreateProducerOptions();
        var config = ProducerConfigMapper.FromOptions(options);

        return new ProducerBuilder<string, string>(config).Build();
    }

    protected KafkaLinkUpdatePublisher CreatePublisher(IProducer<string, string> producer, KafkaProducerOptions? options = null)
    {
        return new KafkaLinkUpdatePublisher(
            producer,
            Options.Create(options ?? CreateProducerOptions()),
            NullLogger<KafkaLinkUpdatePublisher>.Instance);
    }

    protected ConsumeResult<string, string> ConsumeMessage()
    {
        var result = _consumer.Consume(TimeSpan.FromSeconds(15));
        Assert.NotNull(result);
        return result;
    }
}
