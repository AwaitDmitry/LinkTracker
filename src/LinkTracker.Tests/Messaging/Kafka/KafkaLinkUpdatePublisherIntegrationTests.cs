using System.Text;
using System.Text.Json;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Shared.Contracts;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Messaging.Kafka;

public class KafkaLinkUpdatePublisherIntegrationTests(KafkaFixture fixture) : KafkaTestBase(fixture)
{
    [Fact]
    public async Task PublishAsync_ContainerKafka_PublishesKeyHeadersAndPayload()
    {
        var request = new LinkUpdatePublishRequest(
            new LinkUpdate(
                67,
                new Uri("https://github.com/owner/repo"),
                "desc",
                [100, 200]),
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            new DateTimeOffset(2026, 4, 25, 12, 30, 0, TimeSpan.Zero));

        using var producer = CreateProducer();
        var sut = CreatePublisher(producer);

        var result = await sut.PublishAsync(request);
        var consumed = ConsumeMessage();
        var payload = JsonSerializer.Deserialize<LinkUpdate>(consumed.Message.Value);

        Assert.True(result.IsSuccess);
        Assert.NotNull(payload);
        Assert.Equal(request.Notification.Id.ToString(), consumed.Message.Key);
        Assert.Equal(request.Notification.Id, payload.Id);
        Assert.Equal(request.Notification.Url, payload.Url);
        Assert.Equal(request.Notification.Description, payload.Description);
        Assert.True(payload.TgChatIds.SequenceEqual(request.Notification.TgChatIds));
        Assert.Equal(request.IdempotencyKey.ToString(), ReadHeader(consumed.Message.Headers, "idempotency-key"));
        Assert.Equal(
            request.CreatedAt.ToString("O"),
            ReadHeader(consumed.Message.Headers, "created-at"));
        Assert.Equal("link-updated", ReadHeader(consumed.Message.Headers, "message-type"));
    }

    [Fact]
    public async Task PublishAsync_OutboxMessage_PublishesStoredKeyHeadersAndPayload()
    {
        var outboxMessage = new OutboxMessage
        {
            Id = 8,
            IdempotencyKey = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            LinkId = 91,
            CreatedAt = new DateTimeOffset(2026, 4, 25, 14, 45, 0, TimeSpan.Zero),
            NextAttemptAt = new DateTimeOffset(2026, 4, 25, 14, 45, 0, TimeSpan.Zero),
            EventType = OutboxEventType.LinkUpdated,
            RetryCount = 0,
            Status = OutboxMessageStatus.Created,
            Payload = JsonSerializer.Serialize(
                new LinkUpdate(
                    91,
                    new Uri("https://github.com/owner/repo"),
                    "stored-desc",
                    [300])),
            ErrorMessages = [],
            Headers =
            [
                "idempotency-key_22222222-2222-2222-2222-222222222222",
                "created-at_2026-04-25T14:45:00.0000000+00:00",
                "message-type_link-updated",
            ],
        };

        using var producer = CreateProducer();
        var sut = CreatePublisher(producer);

        var result = await sut.PublishAsync(outboxMessage);
        var consumed = ConsumeMessage();
        var payload = JsonSerializer.Deserialize<LinkUpdate>(consumed.Message.Value);

        Assert.True(result.IsSuccess);
        Assert.NotNull(payload);
        Assert.Equal(outboxMessage.LinkId.ToString(), consumed.Message.Key);
        Assert.Equal(91, payload.Id);
        Assert.Equal("stored-desc", payload.Description);
        Assert.Equal("22222222-2222-2222-2222-222222222222", ReadHeader(consumed.Message.Headers, "idempotency-key"));
        Assert.Equal("2026-04-25T14:45:00.0000000+00:00", ReadHeader(consumed.Message.Headers, "created-at"));
        Assert.Equal("link-updated", ReadHeader(consumed.Message.Headers, "message-type"));
    }

    private static string ReadHeader(Confluent.Kafka.Headers headers, string headerName)
    {
        return Encoding.UTF8.GetString(headers.GetLastBytes(headerName));
    }
}
