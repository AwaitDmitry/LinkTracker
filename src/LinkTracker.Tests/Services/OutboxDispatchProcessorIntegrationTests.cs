using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Dapper;
using LinkTracker.Scrapper.Application.Configuration;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Application.Policies;
using LinkTracker.Scrapper.Application.Services.OutBoxDispatching;
using LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Configuration;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Publishers;
using LinkTracker.Shared.Contracts;
using LinkTracker.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Services;

public class OutboxDispatchProcessorIntegrationTests(PostgresFixture postgresFixture, KafkaFixture kafkaFixture)
    : DatabaseTestBase(postgresFixture), IClassFixture<KafkaFixture>
{
    private readonly KafkaFixture _kafkaFixture = kafkaFixture;

    [Fact]
    public async Task DispatchPendingMessagesAsync_PublishesKafkaMessageAndMarksOutboxRowAsSent()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 4, 26, 10, 16, 0, TimeSpan.Zero));
        var topicName = $"linktracker-tests-{Guid.NewGuid():N}";
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = _kafkaFixture.BootstrapServers,
        }).Build();

        await adminClient.CreateTopicsAsync(
        [
            new TopicSpecification
            {
                Name = topicName,
                NumPartitions = 1,
                ReplicationFactor = 1,
            },
        ]);

        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = _kafkaFixture.BootstrapServers,
            GroupId = $"linktracker-tests-consumer-{Guid.NewGuid():N}",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            AllowAutoCreateTopics = false,
        }).Build();

        consumer.Assign(new TopicPartitionOffset(topicName, new Partition(0), Offset.Beginning));

        try
        {
            var repository = new DapperOutboxRepository(DataSource);
            var dispatcherOptions = Options.Create(new OutboxDispatcherOptions
            {
                BatchSize = 10,
                BaseRetryDelaySeconds = 5,
                MaxRetryDelaySeconds = 60,
                MaxRetryCount = 10,
            });
            var kafkaProducerOptions = Options.Create(new KafkaProducerOptions
            {
                BootstrapServers = _kafkaFixture.BootstrapServers,
                Topic = topicName,
                ClientId = $"linktracker-tests-{Guid.NewGuid():N}",
                MessageTimeoutMs = 10000,
            });
            using var producer = new ProducerBuilder<string, string>(
                ProducerConfigMapper.FromOptions(kafkaProducerOptions.Value)).Build();

            var publisher = new KafkaLinkUpdatePublisher(
                producer,
                kafkaProducerOptions,
                NullLogger<KafkaLinkUpdatePublisher>.Instance);

            var processor = new OutboxDispatchProcessor(
                repository,
                publisher,
                new ExponentialOutboxRetryPolicy(dispatcherOptions),
                timeProvider,
                dispatcherOptions,
                NullLogger<OutboxDispatchProcessor>.Instance);

            var outboxMessage = new OutboxMessage
            {
                IdempotencyKey = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                LinkId = 123,
                CreatedAt = new DateTimeOffset(2026, 4, 26, 10, 15, 0, TimeSpan.Zero),
                NextAttemptAt = new DateTimeOffset(2026, 4, 26, 10, 15, 0, TimeSpan.Zero),
                EventType = OutboxEventType.LinkUpdated,
                RetryCount = 0,
                Status = OutboxMessageStatus.Created,
                Payload = JsonSerializer.Serialize(
                    new LinkUpdate(
                        123,
                        new Uri("https://github.com/owner/repo"),
                        "stored-description",
                        [500])),
                ErrorMessages = [],
                Headers =
                [
                    "idempotency-key_33333333-3333-3333-3333-333333333333",
                    "created-at_2026-04-26T10:15:00.0000000+00:00",
                    "message-type_link-updated",
                ],
            };

            await repository.AddRangeAsync([outboxMessage]);

            await processor.DispatchPendingMessagesAsync(CancellationToken.None);

            var consumed = consumer.Consume(TimeSpan.FromSeconds(15));
            Assert.NotNull(consumed);
            Assert.Equal(outboxMessage.LinkId.ToString(), consumed.Message.Key);
            Assert.Equal(outboxMessage.Payload, consumed.Message.Value);
            Assert.Equal("33333333-3333-3333-3333-333333333333", ReadHeader(consumed.Message.Headers, "idempotency-key"));
            Assert.Equal("2026-04-26T10:15:00.0000000+00:00", ReadHeader(consumed.Message.Headers, "created-at"));
            Assert.Equal("link-updated", ReadHeader(consumed.Message.Headers, "message-type"));

            await using var connection = await DataSource.OpenConnectionAsync();
            var row = await connection.QuerySingleAsync<OutboxMessageRow>(
                """
                SELECT id, status, sent_at
                FROM outbox_messages
                WHERE idempotency_key = @IdempotencyKey
                """,
                new { outboxMessage.IdempotencyKey });

            Assert.Equal((short)OutboxMessageStatus.Sent, row.Status);
            Assert.NotNull(row.SentAt);

            var pending = await repository.GetPendingMessagesAsync(10, timeProvider.GetUtcNow().AddMinutes(1));
            Assert.Empty(pending);
        }
        finally
        {
            consumer.Close();

            try
            {
                await adminClient.DeleteTopicsAsync([topicName]);
            }
            catch
            {
                // ignored
            }
        }
    }

    private static string ReadHeader(Headers headers, string headerName)
    {
        return Encoding.UTF8.GetString(headers.GetLastBytes(headerName));
    }

    private class OutboxMessageRow
    {
        public long Id { get; set; }

        public short Status { get; set; }

        public DateTimeOffset? SentAt { get; set; }
    }
}
