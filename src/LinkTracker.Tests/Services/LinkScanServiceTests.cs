using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Clients;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Configuration;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Application.Services.LinkChecking;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LinkTracker.Tests.Services;

public class LinkScanServiceTests
{
    private readonly ILinkRepository _linkRepository = Substitute.For<ILinkRepository>();
    private readonly ILinkChecker _linkChecker = Substitute.For<ILinkChecker>();

    private LinkScanService CreateSut(int batchSize = 100, int maxParallelism = 4)
    {
        var schedulerOptions = Options.Create(new SchedulerOptions
        {
            BatchSize = batchSize,
            MaxDegreeOfParallelism = maxParallelism,
        });

        return new LinkScanService(
            _linkRepository,
            new[] { _linkChecker },
            schedulerOptions,
            NullLogger<LinkScanService>.Instance);
    }

    [Fact]
    public async Task ScanAsync_NoLinks_ReturnsEmptyBatch()
    {
        _linkRepository.GetLinksToCheckAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<(TrackedLink, IReadOnlyList<long>)>());

        var sut = CreateSut();
        var result = await sut.ScanAsync();

        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task ScanAsync_UpdatedLink_ReturnsUpdatedItem()
    {
        var link = MakeLink(1, "https://github.com/owner/repo",
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var chatIds = new long[] { 100 };
        IReadOnlyList<LinkUpdateInfo> updates =
        [
            new("New Issue", "user1", DateTime.UtcNow, "body", LinkUpdateType.NewIssue),
        ];

        _linkRepository.GetLinksToCheckAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<(TrackedLink, IReadOnlyList<long>)> { (link, chatIds) });
        _linkChecker.CanHandle(link.Url).Returns(true);
        _linkChecker.GetUpdatesAsync(link.Url, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<LinkUpdateInfo>, Failure>(updates));

        var sut = CreateSut();
        var result = await sut.ScanAsync();

        var item = Assert.Single(result.Items);
        Assert.Equal(LinkScanOutcomeKind.Updated, item.OutcomeKind);
        Assert.Equal(link.Id, item.LinkId);
        Assert.Equal(link.Url, item.Url);
        Assert.Equal(chatIds, item.ChatIds);
        Assert.Equal(updates, item.Updates);
        Assert.Null(item.Error);
    }

    [Fact]
    public async Task ScanAsync_CheckerFails_ReturnsFailedItem()
    {
        var link = MakeLink(1, "https://github.com/fail/repo",
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var chatIds = new long[] { 100, 200 };

        _linkRepository.GetLinksToCheckAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<(TrackedLink, IReadOnlyList<long>)> { (link, chatIds) });
        _linkChecker.CanHandle(link.Url).Returns(true);
        _linkChecker.GetUpdatesAsync(link.Url, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<IReadOnlyList<LinkUpdateInfo>, Failure>(
                Error.Failure(null, "API error")));

        var sut = CreateSut();
        var result = await sut.ScanAsync();

        var item = Assert.Single(result.Items);
        Assert.Equal(LinkScanOutcomeKind.Failed, item.OutcomeKind);
        Assert.Equal(link.Url, item.Url);
        Assert.Equal(chatIds, item.ChatIds);
        Assert.NotNull(item.Error);
        Assert.Empty(item.Updates);
    }

    [Fact]
    public async Task ScanAsync_NoUpdates_ReturnsNoUpdatesItem()
    {
        var lastUpdatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var link = MakeLink(1, "https://github.com/owner/repo", lastUpdatedAt);

        _linkRepository.GetLinksToCheckAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<(TrackedLink, IReadOnlyList<long>)> { (link, new long[] { 1 }) });
        _linkChecker.CanHandle(link.Url).Returns(true);
        _linkChecker.GetUpdatesAsync(link.Url, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<LinkUpdateInfo>, Failure>([]));

        var sut = CreateSut();
        var result = await sut.ScanAsync();

        var item = Assert.Single(result.Items);
        Assert.Equal(LinkScanOutcomeKind.NoUpdates, item.OutcomeKind);
        Assert.Equal(lastUpdatedAt, item.LastUpdatedAt);
        Assert.Empty(item.Updates);
        Assert.Null(item.Error);
    }

    [Fact]
    public async Task ScanAsync_NoCheckerForUrl_SkipsLink()
    {
        var link = MakeLink(1, "https://unknown.com/page",
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        _linkRepository.GetLinksToCheckAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<(TrackedLink, IReadOnlyList<long>)> { (link, new long[] { 1 }) });
        _linkChecker.CanHandle(link.Url).Returns(false);

        var sut = CreateSut();
        var result = await sut.ScanAsync();

        Assert.Empty(result.Items);
    }

    private static TrackedLink MakeLink(long id, string url, DateTime? lastUpdatedAt = null) => new()
    {
        Id = id,
        Url = new Uri(url),
        Tags = [],
        LastCheckedAt = DateTime.UtcNow,
        LastUpdatedAt = lastUpdatedAt,
    };
}
