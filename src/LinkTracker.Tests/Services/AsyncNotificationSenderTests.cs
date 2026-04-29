using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Messaging;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot;
using LinkTracker.Shared.Errors;
using NSubstitute;

namespace LinkTracker.Tests.Services;

public class AsyncNotificationSenderTests
{
    private readonly ILinkUpdatePublisher _publisher = Substitute.For<ILinkUpdatePublisher>();
    private readonly AsyncNotificationSender _sut;

    public AsyncNotificationSenderTests()
    {
        _sut = new AsyncNotificationSender(_publisher);
    }

    [Fact]
    public async Task SendUpdatesAsync_NoUpdates_DoesNotPublish()
    {
        var result = await _sut.SendUpdatesAsync(
            67,
            new Uri("https://github.com/owner/repo"),
            [100, 200],
            []);

        Assert.True(result.IsSuccess);
        await _publisher.DidNotReceive().PublishAsync(
            Arg.Any<LinkUpdatePublishRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendUpdatesAsync_OneLinkWithTwoUpdates_SortsUpdatesAndBuildsPublishRequests()
    {
        const long linkId = 89;
        var url = new Uri("https://github.com/owner/repo");
        var chatIds = new long[] { 100, 200 };
        var updates = new List<LinkUpdateInfo>
        {
            new("Newer title", "newer-author", new DateTime(2026, 4, 25, 12, 0, 0, DateTimeKind.Utc),
                "newer preview", LinkUpdateType.NewIssue),
            new("Older title", "older-author", new DateTime(2026, 4, 25, 10, 0, 0, DateTimeKind.Utc),
                "older preview", LinkUpdateType.NewPullRequest),
        };

        var capturedRequests = new List<LinkUpdatePublishRequest>();
        _publisher.PublishAsync(Arg.Any<LinkUpdatePublishRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedRequests.Add(callInfo.ArgAt<LinkUpdatePublishRequest>(0));
                return UnitResult.Success<Failure>();
            });

        var result = await _sut.SendUpdatesAsync(linkId, url, chatIds, updates);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, capturedRequests.Count);

        Assert.Contains("Older title", capturedRequests[0].Notification.Description);
        Assert.Contains("Newer title", capturedRequests[1].Notification.Description);

        Assert.All(capturedRequests, request =>
        {
            Assert.Equal(linkId, request.Notification.Id);
            Assert.Equal(url, request.Notification.Url);
            Assert.True(request.Notification.TgChatIds.SequenceEqual(chatIds));
            Assert.NotEqual(Guid.Empty, request.IdempotencyKey);
        });

        Assert.Equal(2, capturedRequests.Select(x => x.IdempotencyKey).Distinct().Count());
    }

    [Fact]
    public async Task SendUpdatesAsync_PublisherFailures_AggregatesErrors()
    {
        var updates = new List<LinkUpdateInfo>
        {
            new("First", "author1", new DateTime(2026, 4, 25, 10, 0, 0, DateTimeKind.Utc),
                "preview1", LinkUpdateType.NewIssue),
            new("Second", "author2", new DateTime(2026, 4, 25, 11, 0, 0, DateTimeKind.Utc),
                "preview2", LinkUpdateType.NewComment),
        };

        var callIndex = 0;
        _publisher.PublishAsync(Arg.Any<LinkUpdatePublishRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callIndex++;
                return callIndex switch
                {
                    1 => UnitResult.Failure(Error.Failure("kafka.timeout", "timeout")),
                    2 => UnitResult.Failure(Error.Failure("kafka.rejected", "rejected")),
                    _ => UnitResult.Success<Failure>(),
                };
            });

        var result = await _sut.SendUpdatesAsync(
            52,
            new Uri("https://github.com/owner/repo"),
            [1],
            updates);

        Assert.True(result.IsFailure);
        Assert.Equal(2, result.Error.Count());
        Assert.Contains(result.Error, x => x.Message == "timeout");
        Assert.Contains(result.Error, x => x.Message == "rejected");
    }

    [Fact]
    public async Task SendErrorReportAsync_BuildsPublishRequest()
    {
        const long linkId = 89;
        const long chatId = 42;
        var url = new Uri("https://github.com/owner/repo");
        var error = new Error("failure", "API timeout", ErrorType.Failure);

        LinkUpdatePublishRequest? request = null;
        _publisher.PublishAsync(Arg.Any<LinkUpdatePublishRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                request = callInfo.ArgAt<LinkUpdatePublishRequest>(0);
                return UnitResult.Success<Failure>();
            });

        var result = await _sut.SendErrorReportAsync(linkId, chatId, url, error);

        Assert.True(result.IsSuccess);
        Assert.NotNull(request);
        Assert.Equal(linkId, request.Notification.Id);
        Assert.Equal(url, request.Notification.Url);
        Assert.Equal([chatId], request.Notification.TgChatIds);
        Assert.Contains("API timeout", request.Notification.Description);
        Assert.NotEqual(Guid.Empty, request.IdempotencyKey);
    }
}
