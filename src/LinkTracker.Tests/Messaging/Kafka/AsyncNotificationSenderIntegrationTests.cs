using System.Text;
using System.Text.Json;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot;
using LinkTracker.Shared.Contracts;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Messaging.Kafka;

public class AsyncNotificationSenderIntegrationTests(KafkaFixture fixture) : KafkaTestBase(fixture)
{
    [Fact]
    public async Task SendUpdatesAsync_OneLinkWithTwoUpdates_PublishesMessagesInSortedOrder()
    {
        const long linkId = 89;
        var url = new Uri("https://github.com/owner/repo");
        long[] chatIds = [10, 20];

        List<LinkUpdateInfo> updates =
        [
            new(
                "Newer title",
                "newer-author",
                new DateTime(2026, 4, 25, 12, 0, 0, DateTimeKind.Utc),
                "newer preview",
                LinkUpdateType.NewIssue),

            new(
                "Older title",
                "older-author",
                new DateTime(2026, 4, 25, 10, 0, 0, DateTimeKind.Utc),
                "older preview",
                LinkUpdateType.NewPullRequest)

        ];

        using var producer = CreateProducer();
        var publisher = CreatePublisher(producer);
        var sut = new AsyncNotificationSender(publisher);

        var result = await sut.SendUpdatesAsync(linkId, url, chatIds, updates);
        var firstMessage = ConsumeMessage();
        var secondMessage = ConsumeMessage();
        var firstPayload = Deserialize(firstMessage.Message.Value);
        var secondPayload = Deserialize(secondMessage.Message.Value);

        Assert.True(result.IsSuccess);
        Assert.Equal(linkId.ToString(), firstMessage.Message.Key);
        Assert.Equal(linkId.ToString(), secondMessage.Message.Key);
        Assert.Contains("Older title", firstPayload.Description);
        Assert.Contains("Newer title", secondPayload.Description);
        Assert.True(firstPayload.TgChatIds.SequenceEqual(chatIds));
        Assert.True(secondPayload.TgChatIds.SequenceEqual(chatIds));
        Assert.NotEqual(
            ReadHeader(firstMessage.Message.Headers, "idempotency-key"),
            ReadHeader(secondMessage.Message.Headers, "idempotency-key"));
    }

    private static LinkUpdate Deserialize(string payload)
    {
        var message = JsonSerializer.Deserialize<LinkUpdate>(payload);
        Assert.NotNull(message);
        return message;
    }

    private static string ReadHeader(Confluent.Kafka.Headers headers, string headerName)
    {
        return Encoding.UTF8.GetString(headers.GetLastBytes(headerName));
    }
}
