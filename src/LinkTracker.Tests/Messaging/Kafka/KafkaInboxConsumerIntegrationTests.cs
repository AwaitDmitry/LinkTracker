using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using CSharpFunctionalExtensions;
using Dapper;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Infrastructure.Messaging.Kafka.Consumers;
using LinkTracker.Bot.Inbox;
using LinkTracker.Bot.Inbox.Models;
using LinkTracker.Bot.Repositories;
using LinkTracker.Bot.Repositories.Orm;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using LinkTracker.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using BotAppDbContext = LinkTracker.Bot.Data.AppDbContext;
using BotDatabaseMigrationRunner = LinkTracker.Bot.Infrastructure.Migrations.DatabaseMigrationRunner;

namespace LinkTracker.Tests.Messaging.Kafka;

[Collection("Postgres")]
[Trait("Category", "Integration")]
public class KafkaInboxConsumerIntegrationTests(PostgresFixture postgresFixture, KafkaFixture kafkaFixture)
    : IClassFixture<KafkaFixture>
{
    private const string Schema = "bot";
    private readonly PostgresFixture _postgresFixture = postgresFixture;
    private readonly KafkaFixture _kafkaFixture = kafkaFixture;

    [Fact]
    public async Task ConsumeAsync_ValidMessage_PersistsInboxMessage()
    {
        var topicName = CreateTopicName();
        await CreateTopicAsync(topicName);

        try
        {
            BotDatabaseMigrationRunner.Migrate(_postgresFixture.ConnectionString, Schema);
            await ResetInboxTableAsync();

            using var serviceProvider = BuildServiceProvider(Schema);
            var dlqPublisher = new RecordingDlqPublisher();
            var options = Options.Create(new KafkaConsumerOptions
            {
                BootstrapServers = _kafkaFixture.BootstrapServers,
                Topic = topicName,
                GroupId = $"linktracker-tests-{Guid.NewGuid():N}",
                ClientId = $"linktracker-tests-{Guid.NewGuid():N}",
                PollTimeoutMs = 100,
            });
            using var sut = new KafkaInboxConsumer(
                serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                dlqPublisher,
                options,
                new TestTimeProvider(new DateTimeOffset(2026, 4, 28, 12, 0, 0, TimeSpan.Zero)),
                NullLogger<KafkaInboxConsumer>.Instance);

            using var producer = CreateProducer();
            using var cts = new CancellationTokenSource();
            var consumeTask = Task.Run(() => sut.ConsumeAsync(cts.Token));

            await Task.Delay(300);

            var idempotencyKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
            var payload = JsonSerializer.Serialize(
                new LinkUpdate(
                    77,
                    new Uri("https://github.com/owner/repo"),
                    "payload",
                    [500]));

            await producer.ProduceAsync(topicName, CreateMessage(payload, idempotencyKey));

            await AwaitConditionAsync(
                async () => await CountInboxRowsAsync(Schema) == 1,
                TimeSpan.FromSeconds(15));

            var row = await GetSingleInboxRowAsync(Schema);
            Assert.NotNull(row);
            Assert.Equal(idempotencyKey, row.IdempotencyKey);
            Assert.Equal((short)InboxMessageStatus.Created, row.Status);
            Assert.Equal(topicName, row.SourceTopic);
            Assert.Equal(payload, row.Payload);
            Assert.Empty(dlqPublisher.Requests);

            await StopConsumerAsync(consumeTask, cts);
        }
        finally
        {
            await DeleteTopicAsync(topicName);
            await ResetInboxTableAsync();
        }
    }

    [Fact]
    public async Task ConsumeAsync_DuplicateMessage_Skips()
    {
        var topicName = CreateTopicName();
        await CreateTopicAsync(topicName);

        try
        {
            BotDatabaseMigrationRunner.Migrate(_postgresFixture.ConnectionString, Schema);
            await ResetInboxTableAsync();

            using var serviceProvider = BuildServiceProvider(Schema);
            var dlqPublisher = new RecordingDlqPublisher();
            var options = Options.Create(new KafkaConsumerOptions
            {
                BootstrapServers = _kafkaFixture.BootstrapServers,
                Topic = topicName,
                GroupId = $"linktracker-tests-{Guid.NewGuid():N}",
                ClientId = $"linktracker-tests-{Guid.NewGuid():N}",
                PollTimeoutMs = 100,
            });
            using var sut = new KafkaInboxConsumer(
                serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                dlqPublisher,
                options,
                new TestTimeProvider(new DateTimeOffset(2026, 4, 28, 12, 0, 0, TimeSpan.Zero)),
                NullLogger<KafkaInboxConsumer>.Instance);

            using var producer = CreateProducer();
            using var cts = new CancellationTokenSource();
            var consumeTask = Task.Run(() => sut.ConsumeAsync(cts.Token));

            await Task.Delay(300, CancellationToken.None);

            var idempotencyKey = Guid.Parse("22222222-2222-2222-2222-222222222222");
            var payload = JsonSerializer.Serialize(
                new LinkUpdate(
                    91,
                    new Uri("https://github.com/owner/repo"),
                    "payload",
                    [700]));

            await producer.ProduceAsync(topicName, CreateMessage(payload, idempotencyKey));
            await producer.ProduceAsync(topicName, CreateMessage(payload, idempotencyKey));

            await AwaitConditionAsync(
                async () => await CountInboxRowsAsync(Schema) == 1,
                TimeSpan.FromSeconds(15));
            await Task.Delay(1000, CancellationToken.None);

            Assert.Equal(1, await CountInboxRowsAsync(Schema));
            Assert.Empty(dlqPublisher.Requests);

            await StopConsumerAsync(consumeTask, cts);
        }
        finally
        {
            await DeleteTopicAsync(topicName);
            await ResetInboxTableAsync();
        }
    }

    private ServiceProvider BuildServiceProvider(string schema)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(
            Options.Create(new BotServiceDatabaseOptions
            {
                ConnectionString = _postgresFixture.ConnectionString,
                Schema = schema,
            }));
        services.AddDbContext<BotAppDbContext>(options => options.UseNpgsql(_postgresFixture.ConnectionString));
        services.AddScoped<IInboxRepository, EfInboxRepository>();

        return services.BuildServiceProvider();
    }

    private async Task<long> CountInboxRowsAsync(string schema)
    {
        await using var connection = new NpgsqlConnection(_postgresFixture.ConnectionString);
        await connection.OpenAsync();

        return await connection.ExecuteScalarAsync<long>(
            $"""SELECT COUNT(*) FROM "{schema}".inbox_messages""");
    }

    private async Task<InboxRow?> GetSingleInboxRowAsync(string schema)
    {
        await using var connection = new NpgsqlConnection(_postgresFixture.ConnectionString);
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<InboxRow>(
            $"""
            SELECT id, idempotency_key, status, payload, source_topic, source_partition, source_offset
            FROM "{schema}".inbox_messages
            """);
    }

    private async Task CreateTopicAsync(string topicName)
    {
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
    }

    private async Task DeleteTopicAsync(string topicName)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = _kafkaFixture.BootstrapServers,
        }).Build();

        try
        {
            await adminClient.DeleteTopicsAsync([topicName]);
        }
        catch
        {
            // ignored
        }
    }

    private async Task ResetInboxTableAsync()
    {
        await using var connection = new NpgsqlConnection(_postgresFixture.ConnectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync($"""TRUNCATE TABLE "{Schema}".inbox_messages RESTART IDENTITY""");
    }

    private IProducer<string, string> CreateProducer()
    {
        return new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = _kafkaFixture.BootstrapServers,
            Acks = Acks.All,
        }).Build();
    }

    private static Message<string, string> CreateMessage(string payload, Guid idempotencyKey)
    {
        return new Message<string, string>
        {
            Key = "77",
            Value = payload,
            Headers =
            [
                new Header("idempotency-key", Encoding.UTF8.GetBytes(idempotencyKey.ToString())),
                new Header("created-at", "2026-04-28T12:00:00.0000000+00:00"u8.ToArray()),
                new Header("message-type", "link-updated"u8.ToArray()),
            ],
        };
    }

    private static async Task AwaitConditionAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var startedAt = DateTime.UtcNow;

        while (DateTime.UtcNow - startedAt < timeout)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("Timed out");
    }

    private static async Task StopConsumerAsync(Task consumeTask, CancellationTokenSource cts)
    {
        cts.Cancel();

        try
        {
            await consumeTask;
        }
        catch (OperationCanceledException)
        {
            // skip
        }
    }

    private static string CreateTopicName() => $"linktracker-tests-{Guid.NewGuid():N}";

    private class RecordingDlqPublisher : IDlqPublisher
    {
        private readonly ConcurrentQueue<DlqPublishRequest> _requests = [];

        public IReadOnlyCollection<DlqPublishRequest> Requests => _requests.ToArray();

        public Task<UnitResult<Failure>> PublishAsync(DlqPublishRequest request, CancellationToken ct = default)
        {
            _requests.Enqueue(request);
            return Task.FromResult(UnitResult.Success<Failure>());
        }
    }

    private class InboxRow
    {
        public long Id { get; set; }

        public Guid IdempotencyKey { get; set; }

        public short Status { get; set; }

        public string Payload { get; set; } = string.Empty;

        public string? SourceTopic { get; set; }

        public int? SourcePartition { get; set; }

        public long? SourceOffset { get; set; }
    }
}
