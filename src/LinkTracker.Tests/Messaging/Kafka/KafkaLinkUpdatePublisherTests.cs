using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Configuration;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Publishers;
using LinkTracker.Shared.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LinkTracker.Tests.Messaging.Kafka;

public class KafkaLinkUpdatePublisherTests
{
    private readonly IProducer<string, string> _producer = Substitute.For<IProducer<string, string>>();
    private readonly KafkaProducerOptions _options = new()
    {
        BootstrapServers = "localhost:9092",
        Topic = "linktracker.scrapper.link.updated",
        ClientId = "linktracker.tests",
        MessageTimeoutMs = 10000,
    };

    private KafkaLinkUpdatePublisher CreateSut()
    {
        return new KafkaLinkUpdatePublisher(
            _producer,
            Options.Create(_options),
            NullLogger<KafkaLinkUpdatePublisher>.Instance);
    }

    [Fact]
    public async Task PublishAsync_PersistedDelivery_UsesKeyAndHeadersFromRequest()
    {
        var sut = CreateSut();
        var request = CreateRequest();

        string? topic = null;
        Message<string, string>? message = null;
        _producer.ProduceAsync(
                Arg.Any<string>(),
                Arg.Any<Message<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                topic = callInfo.ArgAt<string>(0);
                message = callInfo.ArgAt<Message<string, string>>(1);

                return new DeliveryResult<string, string>
                {
                    Status = PersistenceStatus.Persisted,
                };
            });

        var result = await sut.PublishAsync(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(_options.Topic, topic);
        Assert.NotNull(message);
        Assert.Equal(request.Notification.Id.ToString(), message.Key);
        Assert.Equal(JsonSerializer.Serialize(request.Notification), message.Value);
        Assert.Equal(
            request.IdempotencyKey.ToString(),
            Encoding.UTF8.GetString(message.Headers!.GetLastBytes("idempotency-key")));
        Assert.Equal(
            request.CreatedAt.ToString("O"),
            Encoding.UTF8.GetString(message.Headers.GetLastBytes("created-at")));
        Assert.Equal(
            "link-updated",
            Encoding.UTF8.GetString(message.Headers.GetLastBytes("message-type")));
    }

    [Fact]
    public async Task PublishAsync_OutboxMessage_UsesStoredKeyHeadersAndPayload()
    {
        var sut = CreateSut();
        var outboxMessage = CreateOutboxMessage();

        string? topic = null;
        Message<string, string>? message = null;
        _producer.ProduceAsync(
                Arg.Any<string>(),
                Arg.Any<Message<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                topic = callInfo.ArgAt<string>(0);
                message = callInfo.ArgAt<Message<string, string>>(1);

                return new DeliveryResult<string, string>
                {
                    Status = PersistenceStatus.Persisted,
                };
            });

        var result = await sut.PublishAsync(outboxMessage);

        Assert.True(result.IsSuccess);
        Assert.Equal(_options.Topic, topic);
        Assert.NotNull(message);
        Assert.Equal(outboxMessage.LinkId.ToString(), message.Key);
        Assert.Equal(outboxMessage.Payload, message.Value);
        Assert.Equal(
            "11111111-1111-1111-1111-111111111111",
            Encoding.UTF8.GetString(message.Headers!.GetLastBytes("idempotency-key")));
        Assert.Equal(
            "2026-04-25T12:30:00.0000000+00:00",
            Encoding.UTF8.GetString(message.Headers.GetLastBytes("created-at")));
        Assert.Equal(
            "link-updated",
            Encoding.UTF8.GetString(message.Headers.GetLastBytes("message-type")));
    }

    [Fact]
    public async Task PublishAsync_NotPersistedDelivery_ReturnsFailure()
    {
        var sut = CreateSut();
        var request = CreateRequest();

        _producer.ProduceAsync(
                Arg.Any<string>(),
                Arg.Any<Message<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(new DeliveryResult<string, string>
            {
                Status = PersistenceStatus.NotPersisted,
            });

        var result = await sut.PublishAsync(request);

        Assert.True(result.IsFailure);
        Assert.Contains("NotPersisted", result.Error.First().Message);
    }

    [Fact]
    public async Task PublishAsync_ProduceException_ReturnsFailure()
    {
        var sut = CreateSut();
        var request = CreateRequest();
        var exception = new ProduceException<string, string>(
            new Error(ErrorCode.Local_MsgTimedOut, "timed out"),
            new DeliveryResult<string, string>());

        _producer.ProduceAsync(
                Arg.Any<string>(),
                Arg.Any<Message<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DeliveryResult<string, string>>(exception));

        var result = await sut.PublishAsync(request);

        Assert.True(result.IsFailure);
        Assert.Contains("timed out", result.Error.First().Message);
    }

    [Fact]
    public async Task PublishAsync_UnexpectedException_ReturnsFailure()
    {
        var sut = CreateSut();
        var request = CreateRequest();

        _producer.ProduceAsync(
                Arg.Any<string>(),
                Arg.Any<Message<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DeliveryResult<string, string>>(new InvalidOperationException("idk")));

        var result = await sut.PublishAsync(request);

        Assert.True(result.IsFailure);
        Assert.Contains("idk", result.Error.First().Message);
    }

    [Fact]
    public async Task PublishAsync_InvalidOutboxHeaderFormat_ReturnsFailure()
    {
        var sut = CreateSut();
        var outboxMessage = CreateOutboxMessage();
        outboxMessage.Headers = ["invalid-header"];

        var result = await sut.PublishAsync(outboxMessage);

        Assert.True(result.IsFailure);
        Assert.Contains("Invalid outbox header format", result.Error.First().Message);
        await _producer.DidNotReceive().ProduceAsync(
            Arg.Any<string>(),
            Arg.Any<Message<string, string>>(),
            Arg.Any<CancellationToken>());
    }

    private static LinkUpdatePublishRequest CreateRequest()
    {
        return new LinkUpdatePublishRequest(
            new LinkUpdate(
                42,
                new Uri("https://github.com/owner/repo"),
                "desc",
                [100, 200]),
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            new DateTimeOffset(2026, 4, 25, 12, 30, 0, TimeSpan.Zero));
    }

    private static OutboxMessage CreateOutboxMessage()
    {
        return new OutboxMessage
        {
            Id = 7,
            IdempotencyKey = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            LinkId = 42,
            CreatedAt = new DateTimeOffset(2026, 4, 25, 12, 30, 0, TimeSpan.Zero),
            NextAttemptAt = new DateTimeOffset(2026, 4, 25, 12, 30, 0, TimeSpan.Zero),
            EventType = OutboxEventType.LinkUpdated,
            RetryCount = 0,
            Status = OutboxMessageStatus.Created,
            Payload = JsonSerializer.Serialize(
                new LinkUpdate(
                    42,
                    new Uri("https://github.com/owner/repo"),
                    "desc",
                    [100, 200])),
            ErrorMessages = [],
            Headers =
            [
                "idempotency-key_11111111-1111-1111-1111-111111111111",
                "created-at_2026-04-25T12:30:00.0000000+00:00",
                "message-type_link-updated",
            ],
        };
    }
}
