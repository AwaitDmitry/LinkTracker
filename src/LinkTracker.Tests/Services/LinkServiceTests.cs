using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Clients;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Services.UseCases;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LinkTracker.Tests.Services;

public class LinkServiceTests
{
    private readonly IChatRepository _chatRepository = Substitute.For<IChatRepository>();
    private readonly ILinkRepository _linkRepository = Substitute.For<ILinkRepository>();
    private readonly ITagRepository _tagRepository = Substitute.For<ITagRepository>();
    private readonly ILinkChecker _linkChecker = Substitute.For<ILinkChecker>();
    private readonly LinkService _sut;

    public LinkServiceTests()
    {
        _linkChecker.CanHandle(Arg.Any<Uri>()).Returns(true);

        _tagRepository.ResolveTagIdsAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var names = callInfo.ArgAt<IReadOnlyList<string>>(0);
                return Task.FromResult<IReadOnlyList<long>>(
                    Enumerable.Range(1, names.Count).Select(i => (long)i).ToList());
            });

        _sut = new LinkService(
            _chatRepository,
            _linkRepository,
            _tagRepository,
            new[] { _linkChecker },
            NullLogger<LinkService>.Instance);
    }

    private static TrackedLink CreateTrackedLink(
        long id = 1,
        string url = "https://github.com/user/repo",
        IReadOnlyList<string>? tags = null)
    {
        return new TrackedLink
        {
            Id = id,
            Url = new Uri(url),
            Tags = tags ?? new List<string> { "tag1" },
            LastCheckedAt = DateTime.UtcNow,
            LastUpdatedAt = null,
        };
    }

    [Fact]
    public async Task RegisterChatAsync_Success_DelegatesToRepository()
    {
        _chatRepository.RegisterAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var result = await _sut.RegisterChatAsync(42);

        Assert.True(result.IsSuccess);
        await _chatRepository.Received(1).RegisterAsync(42, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterChatAsync_Conflict_ForwardsRepositoryError()
    {
        _chatRepository.RegisterAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(Error.Conflict(null, "Чат уже зарегистрирован")));

        var result = await _sut.RegisterChatAsync(42);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error.First().Type);
    }

    [Fact]
    public async Task DeleteChatAsync_Success_RemovesLinksForChat()
    {
        _chatRepository.DeleteAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var result = await _sut.DeleteChatAsync(42);

        Assert.True(result.IsSuccess);
        await _linkRepository.Received(1).RemoveAllByChatAsync(42, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteChatAsync_NotFound_DoesNotRemoveLinks()
    {
        _chatRepository.DeleteAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(Error.NotFound(null, "Чат не найден")));

        var result = await _sut.DeleteChatAsync(42);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.First().Type);
        await _linkRepository.DidNotReceive().RemoveAllByChatAsync(Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLinksAsync_ChatNotExists_AutoRegistersAndReturnsLinks()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(false);
        _chatRepository.RegisterAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());
        _linkRepository.GetAllAsync(42, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<TrackedLink>, Failure>(new List<TrackedLink>()));

        var result = await _sut.GetLinksAsync(42);

        Assert.True(result.IsSuccess);
        await _chatRepository.Received(1).RegisterAsync(42, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLinksAsync_ChatExists_ReturnsLinksFromRepository()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        var trackedLinks = new List<TrackedLink>
        {
            CreateTrackedLink(id: 1, url: "https://github.com/a/b", tags: new List<string> { "t1" }),
            CreateTrackedLink(id: 2, url: "https://github.com/c/d", tags: new List<string> { "t2", "t3" }),
        };

        _linkRepository.GetAllAsync(42, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<TrackedLink>, Failure>(trackedLinks));

        var result = await _sut.GetLinksAsync(42);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Size);
        Assert.Equal(2, result.Value.Links.Count);

        Assert.Equal(new Uri("https://github.com/a/b"), result.Value.Links[0].Url);
        Assert.Equal(1, result.Value.Links[0].Id);
        Assert.Equal(new List<string> { "t1" }, result.Value.Links[0].Tags);

        Assert.Equal(new Uri("https://github.com/c/d"), result.Value.Links[1].Url);
        Assert.Equal(2, result.Value.Links[1].Id);
        Assert.Equal(new List<string> { "t2", "t3" }, result.Value.Links[1].Tags);
    }

    [Fact]
    public async Task GetLinksAsync_EmptyList_ReturnsSizeZero()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        _linkRepository.GetAllAsync(42, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<TrackedLink>, Failure>(new List<TrackedLink>()));

        var result = await _sut.GetLinksAsync(42);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Links);
        Assert.Equal(0, result.Value.Size);
    }

    [Fact]
    public async Task GetLinksAsync_RepositoryFailure_ForwardsError()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        _linkRepository.GetAllAsync(42, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<IReadOnlyList<TrackedLink>, Failure>(
                Error.Failure(null, "Internal error")));

        var result = await _sut.GetLinksAsync(42);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Failure, result.Error.First().Type);
    }

    [Fact]
    public async Task AddLinkAsync_ChatNotExists_AutoRegistersAndAddsLink()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(false);
        _chatRepository.RegisterAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var url = new Uri("https://github.com/user/repo");
        var tags = new List<string> { "tag1" };
        var trackedLink = CreateTrackedLink(id: 1, url: url.ToString(), tags: tags);

        _linkRepository.AddAsync(42, url, Arg.Any<IReadOnlyList<long>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<TrackedLink, Failure>(trackedLink));

        var result = await _sut.AddLinkAsync(42, new AddLinkRequest(url, tags));

        Assert.True(result.IsSuccess);
        await _chatRepository.Received(1).RegisterAsync(42, Arg.Any<CancellationToken>());
        await _linkRepository.Received(1).AddAsync(42, url, Arg.Any<IReadOnlyList<long>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddLinkAsync_Success_MapsTrackedLinkToLinkResponse()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        var url = new Uri("https://github.com/user/repo");
        var tags = new List<string> { "important", "backend" };
        var trackedLink = CreateTrackedLink(id: 7, url: url.ToString(), tags: tags);

        _linkRepository.AddAsync(42, url, Arg.Any<IReadOnlyList<long>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<TrackedLink, Failure>(trackedLink));

        var result = await _sut.AddLinkAsync(42, new AddLinkRequest(url, tags));

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.Id);
        Assert.Equal(url, result.Value.Url);
        Assert.Equal(tags, result.Value.Tags);
    }

    [Fact]
    public async Task AddLinkAsync_PassesCorrectArguments_ToRepository()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        var url = new Uri("https://github.com/user/repo");
        var tags = new List<string> { "tag1", "tag2" };
        var trackedLink = CreateTrackedLink(id: 1, url: url.ToString(), tags: tags);

        _linkRepository.AddAsync(42, url, Arg.Any<IReadOnlyList<long>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<TrackedLink, Failure>(trackedLink));

        await _sut.AddLinkAsync(42, new AddLinkRequest(url, tags));

        await _tagRepository.Received(1).ResolveTagIdsAsync(
            Arg.Is<IReadOnlyList<string>>(t => t.SequenceEqual(tags)),
            Arg.Any<CancellationToken>());
        await _linkRepository.Received(1).AddAsync(
            42,
            url,
            Arg.Any<IReadOnlyList<long>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddLinkAsync_Conflict_ForwardsRepositoryError()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        var url = new Uri("https://github.com/user/repo");

        _linkRepository.AddAsync(42, url, Arg.Any<IReadOnlyList<long>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<TrackedLink, Failure>(
                Error.Conflict(null, "Ссылка уже отслеживается")));

        var result = await _sut.AddLinkAsync(42, new AddLinkRequest(url, ["tag1"]));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error.First().Type);
    }

    [Fact]
    public async Task RemoveLinkAsync_ChatNotExists_AutoRegistersAndRemovesLink()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(false);
        _chatRepository.RegisterAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var url = new Uri("https://github.com/user/repo");
        var trackedLink = CreateTrackedLink(id: 1, url: url.ToString());

        _linkRepository.RemoveAsync(42, url, Arg.Any<CancellationToken>())
            .Returns(Result.Success<TrackedLink, Failure>(trackedLink));

        var result = await _sut.RemoveLinkAsync(42, new RemoveLinkRequest(url));

        Assert.True(result.IsSuccess);
        await _chatRepository.Received(1).RegisterAsync(42, Arg.Any<CancellationToken>());
        await _linkRepository.Received(1).RemoveAsync(42, url, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveLinkAsync_Success_MapsTrackedLinkToLinkResponse()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        var url = new Uri("https://github.com/user/repo");
        var tags = new List<string> { "tag1" };
        var trackedLink = CreateTrackedLink(id: 5, url: url.ToString(), tags: tags);

        _linkRepository.RemoveAsync(42, url, Arg.Any<CancellationToken>())
            .Returns(Result.Success<TrackedLink, Failure>(trackedLink));

        var result = await _sut.RemoveLinkAsync(42, new RemoveLinkRequest(url));

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.Id);
        Assert.Equal(url, result.Value.Url);
        Assert.Equal(tags, result.Value.Tags);
    }

    [Fact]
    public async Task RemoveLinkAsync_LinkNotFound_ForwardsRepositoryError()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        var url = new Uri("https://github.com/user/repo");

        _linkRepository.RemoveAsync(42, url, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<TrackedLink, Failure>(
                Error.NotFound(null, "Ссылка не найдена")));

        var result = await _sut.RemoveLinkAsync(42, new RemoveLinkRequest(url));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.First().Type);
    }

    [Fact]
    public async Task RemoveLinkAsync_PassesCorrectUrl_ToRepository()
    {
        _chatRepository.ExistsAsync(42, Arg.Any<CancellationToken>())
            .Returns(true);

        var url = new Uri("https://stackoverflow.com/questions/12345");
        var trackedLink = CreateTrackedLink(id: 3, url: url.ToString());

        _linkRepository.RemoveAsync(42, url, Arg.Any<CancellationToken>())
            .Returns(Result.Success<TrackedLink, Failure>(trackedLink));

        await _sut.RemoveLinkAsync(42, new RemoveLinkRequest(url));

        await _linkRepository.Received(1).RemoveAsync(42, url, Arg.Any<CancellationToken>());
    }
}
