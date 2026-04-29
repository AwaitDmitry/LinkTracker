using CSharpFunctionalExtensions;
using LinkTracker.Bot.Controllers;
using LinkTracker.Bot.Services;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace LinkTracker.Tests.Controllers;

public class UpdatesControllerTests
{
    private readonly IBotUpdateService _botUpdateService = Substitute.For<IBotUpdateService>();
    private readonly UpdatesController _sut;

    public UpdatesControllerTests()
    {
        _sut = new UpdatesController(_botUpdateService);
    }

    [Fact]
    public async Task PostUpdate_ValidUpdate_Returns200Ok()
    {
        var update = new LinkUpdate(
            1,
            new Uri("https://github.com/user/repo"),
            "test",
            [42]
        );

        _botUpdateService.ProcessUpdateAsync(update, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var result = await _sut.Update(update, CancellationToken.None);

        Assert.IsType<OkResult>(result);
    }

    [Fact]
    public async Task PostUpdate_ValidationError_Returns400()
    {
        var update = new LinkUpdate(
            1,
            null!,
            string.Empty,
            [42]
        );

        var failure = Error.Validation(null, "URL не может быть пустым", "url").ToFailure();
        _botUpdateService.ProcessUpdateAsync(update, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(failure));

        var result = await _sut.Update(update, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(400, objectResult.StatusCode);
    }

    [Fact]
    public async Task PostUpdate_NotFoundError_Returns404()
    {
        var update = new LinkUpdate(
            1,
            new Uri("https://example.com"),
            string.Empty,
            [42]
        );

        var failure = Error.NotFound(null, "Чат не найден");
        _botUpdateService.ProcessUpdateAsync(update, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(failure));

        var result = await _sut.Update(update, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(404, objectResult.StatusCode);
    }

    [Fact]
    public async Task PostUpdate_ServiceCalled_WithCorrectUpdate()
    {
        var update = new LinkUpdate(
            5,
            new Uri("https://github.com/test"),
            "desc",
            [1, 2]
        );

        _botUpdateService.ProcessUpdateAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        await _sut.Update(update, CancellationToken.None);

        await _botUpdateService.Received(1)
            .ProcessUpdateAsync(update, Arg.Any<CancellationToken>());
    }
}
