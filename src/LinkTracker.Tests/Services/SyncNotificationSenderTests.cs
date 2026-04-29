using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Helpers;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using NSubstitute;

namespace LinkTracker.Tests.Services;

public class SyncNotificationSenderTests
{
    private readonly IBotClient _botClient = Substitute.For<IBotClient>();
    private readonly SyncNotificationSender _sut;

    public SyncNotificationSenderTests()
    {
        _sut = new SyncNotificationSender(_botClient);
    }

    [Fact]
    public async Task SendUpdatesAsync_CallsBotClientWithFormattedDescription()
    {
        const long linkId = 123;
        var url = new Uri("https://github.com/owner/repo");
        var chatIds = new long[] { 100, 200 };
        var updates = new List<LinkUpdateInfo>
        {
            new("New Issue", "user1", new DateTime(2025, 6, 15, 12, 30, 0, DateTimeKind.Utc),
                "Issue body text", LinkUpdateType.NewIssue),
        };

        _botClient.SendUpdateAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var result = await _sut.SendUpdatesAsync(linkId, url, chatIds, updates);

        Assert.True(result.IsSuccess);
        await _botClient.Received(1).SendUpdateAsync(
            Arg.Is<LinkUpdate>(u =>
                u.Id == linkId &&
                u.Url == url &&
                u.TgChatIds.SequenceEqual(chatIds) &&
                u.Description.Contains("Issue") &&
                u.Description.Contains("New Issue") &&
                u.Description.Contains("user1")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendErrorReportAsync_CallsBotClientWithErrorMessage()
    {
        const long linkId = 321;
        var url = new Uri("https://github.com/fail/repo");
        var error = new Error("failure", "API timeout", ErrorType.Failure);

        _botClient.SendUpdateAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var result = await _sut.SendErrorReportAsync(linkId, 100, url, error);

        Assert.True(result.IsSuccess);
        await _botClient.Received(1).SendUpdateAsync(
            Arg.Is<LinkUpdate>(u =>
                u.Id == linkId &&
                u.Url == url &&
                u.TgChatIds.Count == 1 &&
                u.TgChatIds[0] == 100 &&
                u.Description.Contains("API timeout")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendUpdatesAsync_BotClientFails_ReturnsFailure()
    {
        const long linkId = 123;
        var url = new Uri("https://github.com/owner/repo");
        var updates = new List<LinkUpdateInfo>
        {
            new("Issue", "user", DateTime.UtcNow, "body", LinkUpdateType.NewIssue),
        };

        _botClient.SendUpdateAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(Error.Failure(null, "Bot unavailable")));

        var result = await _sut.SendUpdatesAsync(linkId, url, new long[] { 1 }, updates);

        Assert.True(result.IsFailure);
    }

    [Theory]
    [InlineData(LinkUpdateType.NewPullRequest, "PR")]
    [InlineData(LinkUpdateType.NewIssue, "Issue")]
    [InlineData(LinkUpdateType.NewAnswer, "Ответ")]
    [InlineData(LinkUpdateType.NewComment, "Комментарий")]
    public void FormatUpdatesDescription_ContainsCorrectTypeLabel(LinkUpdateType type, string expectedLabel)
    {
        var update = new LinkUpdateInfo("Title", "author", DateTime.UtcNow, "preview", type);

        var description = UpdateFormatter.FormatUpdateDescription(update);

        Assert.Contains(expectedLabel, description);
        Assert.Contains("Title", description);
        Assert.Contains("author", description);
    }
}
