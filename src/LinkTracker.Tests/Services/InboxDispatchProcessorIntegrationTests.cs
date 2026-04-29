using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using CSharpFunctionalExtensions;
using Dapper;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Infrastructure.Messaging.Kafka.Models;
using LinkTracker.Bot.Infrastructure.Messaging.Kafka.Publishers;
using LinkTracker.Bot.Inbox;
using LinkTracker.Bot.Inbox.Models;
using LinkTracker.Bot.Inbox.Policies;
using LinkTracker.Bot.Inbox.Services;
using LinkTracker.Bot.Repositories.Orm;
using LinkTracker.Bot.Services;
using LinkTracker.Shared.Contracts;
using LinkTracker.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;
using BotAppDbContext = LinkTracker.Bot.Data.AppDbContext;
using BotDatabaseMigrationRunner = LinkTracker.Bot.Infrastructure.Migrations.DatabaseMigrationRunner;
using LinkFailure = LinkTracker.Shared.Errors.Failure;
using SharedError = LinkTracker.Shared.Errors.Error;

namespace LinkTracker.Tests.Services;

[Collection("Postgres")]
[Trait("Category", "Integration")]
public class InboxDispatchProcessorIntegrationTests(PostgresFixture postgresFixture, KafkaFixture kafkaFixture)
    : IClassFixture<KafkaFixture>
{
    private const string Schema = "bot";
    private readonly PostgresFixture _postgresFixture = postgresFixture;
    private readonly KafkaFixture _kafkaFixture = kafkaFixture;

    [Fact]
    public async Task DispatchPendingMessagesAsync_RetryableFailureThenSuccess_ProcessesMessageOnSecondAttempt()
    {
        var now = new DateTimeOffset(2026, 4, 28, 15, 30, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);

        BotDatabaseMigrationRunner.Migrate(_postgresFixture.ConnectionString, Schema);
        await ResetInboxTableAsync();

        var options = new DbContextOptionsBuilder<BotAppDbContext>()
            .UseNpgsql(_postgresFixture.ConnectionString)
            .Options;
        await using var dbContext = new BotAppDbContext(
            options,
            Options.Create(new BotServiceDatabaseOptions
            {
                ConnectionString = _postgresFixture.ConnectionString,
                Schema = Schema,
            }));
        var repository = new EfInboxRepository(dbContext);

        var message = CreateInboxMessage(
            idempotencyKey: Guid.Parse("55555555-5555-5555-5555-555555555555"),
            linkId: 321,
            chatId: 901,
            now: now);

        await repository.AddAsync(message);

        var botUpdateService = Substitute.For<IBotUpdateService>();
        var processAttempt = 0;
        botUpdateService.ProcessUpdateAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                processAttempt++;

                return processAttempt == 1
                    ? Task.FromResult(UnitResult.Failure(SharedError.Failure(null, "telegram unavailable")))
                    : Task.FromResult(UnitResult.Success<LinkFailure>());
            });

        var dispatcherOptions = Options.Create(new InboxDispatcherOptions
        {
            BatchSize = 10,
            BaseRetryDelaySeconds = 5,
            MaxRetryDelaySeconds = 60,
            MaxRetryCount = 3,
        });

        var dlqPublisher = Substitute.For<IDlqPublisher>();
        var sut = new InboxDispatchProcessor(
            repository,
            botUpdateService,
            dlqPublisher,
            new ExponentialInboxRetryPolicy(dispatcherOptions),
            timeProvider,
            dispatcherOptions,
            NullLogger<InboxDispatchProcessor>.Instance);

        await sut.DispatchPendingMessagesAsync(CancellationToken.None);

        var afterFirstAttempt = await repository.GetByIdAsync(message.Id);
        Assert.NotNull(afterFirstAttempt);
        Assert.Equal(InboxMessageStatus.ProcessingFailed, afterFirstAttempt.Status);
        Assert.Equal(1, afterFirstAttempt.RetryCount);
        Assert.Equal(now.AddSeconds(5), afterFirstAttempt.NextAttemptAt);
        Assert.Equal(["telegram unavailable"], afterFirstAttempt.ErrorMessages);
        Assert.Null(afterFirstAttempt.ProcessedAt);
        Assert.Null(afterFirstAttempt.DlqPublishedAt);

        timeProvider.Advance(TimeSpan.FromSeconds(5));

        await sut.DispatchPendingMessagesAsync(CancellationToken.None);

        var afterSecondAttempt = await repository.GetByIdAsync(message.Id);
        Assert.NotNull(afterSecondAttempt);
        Assert.Equal(InboxMessageStatus.Processed, afterSecondAttempt.Status);
        Assert.Equal(1, afterSecondAttempt.RetryCount);
        Assert.Equal(["telegram unavailable"], afterSecondAttempt.ErrorMessages);
        Assert.Equal(now.AddSeconds(5), afterSecondAttempt.ProcessedAt);
        Assert.Null(afterSecondAttempt.DlqPublishedAt);

        await botUpdateService.Received(2).ProcessUpdateAsync(
            Arg.Any<LinkUpdate>(),
            Arg.Any<CancellationToken>());
        await dlqPublisher.DidNotReceive().PublishAsync(
            Arg.Any<DlqPublishRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DispatchPendingMessagesAsync_RetryableFailureThenExhausted_StatusIsDlqOnSecondAttempt()
    {
        var topicName = $"linktracker-tests-{Guid.NewGuid():N}";
        var now = new DateTimeOffset(2026, 4, 28, 16, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);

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
            BotDatabaseMigrationRunner.Migrate(_postgresFixture.ConnectionString, Schema);
            await ResetInboxTableAsync();

            var options = new DbContextOptionsBuilder<BotAppDbContext>()
                .UseNpgsql(_postgresFixture.ConnectionString)
                .Options;
            await using var dbContext = new BotAppDbContext(
                options,
                Options.Create(new BotServiceDatabaseOptions
                {
                    ConnectionString = _postgresFixture.ConnectionString,
                    Schema = Schema,
                }));
            var repository = new EfInboxRepository(dbContext);

            var message = CreateInboxMessage(
                idempotencyKey: Guid.Parse("66666666-6666-6666-6666-666666666666"),
                linkId: 654,
                chatId: 902,
                now: now);

            await repository.AddAsync(message);

            var botUpdateService = Substitute.For<IBotUpdateService>();
            botUpdateService.ProcessUpdateAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromResult(UnitResult.Failure(SharedError.Failure(null, "telegram unavailable"))));

            using var dlqPublisher = new KafkaDlqPublisher(
                Options.Create(new KafkaDlqOptions
                {
                    BootstrapServers = _kafkaFixture.BootstrapServers,
                    Topic = topicName,
                    ClientId = $"linktracker-tests-{Guid.NewGuid():N}",
                    MessageTimeoutMs = 10000,
                }),
                timeProvider,
                NullLogger<KafkaDlqPublisher>.Instance);

            var dispatcherOptions = Options.Create(new InboxDispatcherOptions
            {
                BatchSize = 10,
                BaseRetryDelaySeconds = 5,
                MaxRetryDelaySeconds = 60,
                MaxRetryCount = 1,
            });

            var sut = new InboxDispatchProcessor(
                repository,
                botUpdateService,
                dlqPublisher,
                new ExponentialInboxRetryPolicy(dispatcherOptions),
                timeProvider,
                dispatcherOptions,
                NullLogger<InboxDispatchProcessor>.Instance);

            await sut.DispatchPendingMessagesAsync(CancellationToken.None);

            var afterFirstAttempt = await repository.GetByIdAsync(message.Id);
            Assert.NotNull(afterFirstAttempt);
            Assert.Equal(InboxMessageStatus.ProcessingFailed, afterFirstAttempt.Status);
            Assert.Equal(1, afterFirstAttempt.RetryCount);
            Assert.Equal(now.AddSeconds(5), afterFirstAttempt.NextAttemptAt);
            Assert.Equal(["telegram unavailable"], afterFirstAttempt.ErrorMessages);
            Assert.Null(afterFirstAttempt.DlqPublishedAt);

            timeProvider.Advance(TimeSpan.FromSeconds(5));

            await sut.DispatchPendingMessagesAsync(CancellationToken.None);

            var consumed = consumer.Consume(TimeSpan.FromSeconds(15));
            Assert.NotNull(consumed);

            var msg = JsonSerializer.Deserialize<DlqModel>(consumed.Message.Value);
            Assert.NotNull(msg);
            Assert.Equal("dispatcher", msg.Source);
            Assert.Equal("processing_exhausted", msg.Reason);
            Assert.Equal(message.IdempotencyKey, msg.IdempotencyKey);
            Assert.Equal(2, msg.RetryCount);
            Assert.Equal(["telegram unavailable", "telegram unavailable"], msg.ErrorMessages);
            Assert.Equal(now.AddSeconds(5), msg.PublishedAt);

            var afterSecondAttempt = await repository.GetByIdAsync(message.Id);
            Assert.NotNull(afterSecondAttempt);
            Assert.Equal(InboxMessageStatus.DlqPublished, afterSecondAttempt.Status);
            Assert.Equal(2, afterSecondAttempt.RetryCount);
            Assert.Equal(["telegram unavailable", "telegram unavailable"], afterSecondAttempt.ErrorMessages);
            Assert.Equal(now.AddSeconds(5), afterSecondAttempt.DlqPublishedAt);

            await botUpdateService.Received(2).ProcessUpdateAsync(
                Arg.Any<LinkUpdate>(),
                Arg.Any<CancellationToken>());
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

            await ResetInboxTableAsync();
        }
    }

    private async Task ResetInboxTableAsync()
    {
        await using var connection = new NpgsqlConnection(_postgresFixture.ConnectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync($"""TRUNCATE TABLE "{Schema}".inbox_messages RESTART IDENTITY""");
    }

    private static InboxMessage CreateInboxMessage(
        Guid idempotencyKey,
        long linkId,
        long chatId,
        DateTimeOffset now)
    {
        return new InboxMessage
        {
            IdempotencyKey = idempotencyKey,
            MessageKey = linkId.ToString(),
            MessageType = "link-updated",
            Payload = JsonSerializer.Serialize(
                new LinkUpdate(
                    linkId,
                    new Uri("https://github.com/owner/repo"),
                    "stored-description",
                    [chatId])),
            Headers =
            [
                $"idempotency-key_{idempotencyKey}",
                $"created-at_{now:O}",
                "message-type_link-updated",
            ],
            ErrorMessages = [],
            CreatedAt = now,
            NextAttemptAt = now,
            RetryCount = 0,
            Status = InboxMessageStatus.Created,
            SourceTopic = "linktracker.scrapper.link.updated",
            SourcePartition = 0,
            SourceOffset = 21,
        };
    }
}
