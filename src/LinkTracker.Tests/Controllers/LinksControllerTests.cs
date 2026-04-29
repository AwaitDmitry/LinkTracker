using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Presenters.Controllers;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace LinkTracker.Tests.Controllers;

public class LinksControllerTests
{
    private readonly ILinkService _linkService = Substitute.For<ILinkService>();
    private readonly LinksController _sut;

    public LinksControllerTests()
    {
        _sut = new LinksController(_linkService);
    }

    [Fact]
    public async Task GetLinks_Success_ReturnsOkWithBody()
    {
        var response = new ListLinksResponse(
            [new LinkResponse(1, new Uri("https://github.com/a/b"), ["t1"])],
            1);

        _linkService.GetLinksAsync(42, Arg.Any<CancellationToken>())
            .Returns(Result.Success<ListLinksResponse, Failure>(response));

        var result = await _sut.GetLinks(42, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<ListLinksResponse>(okResult.Value);
        Assert.Equal(1, body.Size);
        Assert.Single(body.Links);
    }

    [Fact]
    public async Task GetLinks_ChatNotFound_Returns404()
    {
        _linkService.GetLinksAsync(42, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ListLinksResponse, Failure>(
                Error.NotFound(null, "Чат не найден")));

        var result = await _sut.GetLinks(42, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(404, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetLinks_PassesCorrectChatId_ToService()
    {
        _linkService.GetLinksAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<ListLinksResponse, Failure>(new ListLinksResponse([], 0)));

        await _sut.GetLinks(99, CancellationToken.None);

        await _linkService.Received(1).GetLinksAsync(99, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddLink_Success_ReturnsOkWithLinkResponse()
    {
        var url = new Uri("https://github.com/user/repo");
        var request = new AddLinkRequest(url, ["tag1"]);
        var linkResponse = new LinkResponse(1, url, ["tag1"]);

        _linkService.AddLinkAsync(42, request, Arg.Any<CancellationToken>())
            .Returns(Result.Success<LinkResponse, Failure>(linkResponse));

        var result = await _sut.AddLink(42, request, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<LinkResponse>(okResult.Value);
        Assert.Equal(url, body.Url);
    }

    [Fact]
    public async Task AddLink_ChatNotFound_Returns404()
    {
        var request = new AddLinkRequest(new Uri("https://github.com/user/repo"), ["tag1"]);

        _linkService.AddLinkAsync(42, request, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LinkResponse, Failure>(
                Error.NotFound(null, "Чат не найден")));

        var result = await _sut.AddLink(42, request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(404, objectResult.StatusCode);
    }

    [Fact]
    public async Task AddLink_Conflict_Returns409()
    {
        var request = new AddLinkRequest(new Uri("https://github.com/user/repo"), ["tag1"]);

        _linkService.AddLinkAsync(42, request, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LinkResponse, Failure>(
                Error.Conflict(null, "Ссылка уже отслеживается")));

        var result = await _sut.AddLink(42, request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(409, objectResult.StatusCode);
    }

    [Fact]
    public async Task AddLink_PassesCorrectArgs_ToService()
    {
        var url = new Uri("https://github.com/user/repo");
        var request = new AddLinkRequest(url, ["tag1", "tag2"]);

        _linkService.AddLinkAsync(Arg.Any<long>(), Arg.Any<AddLinkRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<LinkResponse, Failure>(new LinkResponse(1, url, ["tag1", "tag2"])));

        await _sut.AddLink(42, request, CancellationToken.None);

        await _linkService.Received(1).AddLinkAsync(42, request, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveLink_Success_ReturnsOkWithLinkResponse()
    {
        var url = new Uri("https://github.com/user/repo");
        var request = new RemoveLinkRequest(url);
        var linkResponse = new LinkResponse(1, url, ["tag1"]);

        _linkService.RemoveLinkAsync(42, request, Arg.Any<CancellationToken>())
            .Returns(Result.Success<LinkResponse, Failure>(linkResponse));

        var result = await _sut.RemoveLink(42, request, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<LinkResponse>(okResult.Value);
        Assert.Equal(url, body.Url);
    }

    [Fact]
    public async Task RemoveLink_ChatNotFound_Returns404()
    {
        var request = new RemoveLinkRequest(new Uri("https://github.com/user/repo"));

        _linkService.RemoveLinkAsync(42, request, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LinkResponse, Failure>(
                Error.NotFound(null, "Чат не найден")));

        var result = await _sut.RemoveLink(42, request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(404, objectResult.StatusCode);
    }

    [Fact]
    public async Task RemoveLink_LinkNotFound_Returns404()
    {
        var request = new RemoveLinkRequest(new Uri("https://github.com/user/repo"));

        _linkService.RemoveLinkAsync(42, request, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LinkResponse, Failure>(
                Error.NotFound(null, "Ссылка не найдена")));

        var result = await _sut.RemoveLink(42, request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(404, objectResult.StatusCode);
    }

    [Fact]
    public async Task RemoveLink_PassesCorrectArgs_ToService()
    {
        var url = new Uri("https://github.com/user/repo");
        var request = new RemoveLinkRequest(url);

        _linkService.RemoveLinkAsync(Arg.Any<long>(), Arg.Any<RemoveLinkRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<LinkResponse, Failure>(new LinkResponse(1, url, ["tag1"])));

        await _sut.RemoveLink(42, request, CancellationToken.None);

        await _linkService.Received(1).RemoveLinkAsync(42, request, Arg.Any<CancellationToken>());
    }
}
