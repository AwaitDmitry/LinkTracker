using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Presenters.Controllers;
using LinkTracker.Shared.Errors;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace LinkTracker.Tests.Controllers;

public class TgChatControllerTests
{
    private readonly ILinkService _linkService = Substitute.For<ILinkService>();
    private readonly TgChatController _sut;

    public TgChatControllerTests()
    {
        _sut = new TgChatController(_linkService);
    }

    [Fact]
    public async Task Register_Success_Returns200Ok()
    {
        _linkService.RegisterChatAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var result = await _sut.Register(42, CancellationToken.None);

        Assert.IsType<OkResult>(result);
    }

    [Fact]
    public async Task Register_Conflict_Returns409()
    {
        _linkService.RegisterChatAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(Error.Conflict(null, "Чат уже зарегистрирован")));

        var result = await _sut.Register(42, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(409, objectResult.StatusCode);
    }

    [Fact]
    public async Task Register_PassesCorrectChatId_ToService()
    {
        _linkService.RegisterChatAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        await _sut.Register(123, CancellationToken.None);

        await _linkService.Received(1).RegisterChatAsync(123, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_Success_Returns200Ok()
    {
        _linkService.DeleteChatAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var result = await _sut.Delete(42, CancellationToken.None);

        Assert.IsType<OkResult>(result);
    }

    [Fact]
    public async Task Delete_NotFound_Returns404()
    {
        _linkService.DeleteChatAsync(42, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(Error.NotFound(null, "Чат не найден")));

        var result = await _sut.Delete(42, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(404, objectResult.StatusCode);
    }

    [Fact]
    public async Task Delete_PassesCorrectChatId_ToService()
    {
        _linkService.DeleteChatAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        await _sut.Delete(456, CancellationToken.None);

        await _linkService.Received(1).DeleteChatAsync(456, Arg.Any<CancellationToken>());
    }
}
