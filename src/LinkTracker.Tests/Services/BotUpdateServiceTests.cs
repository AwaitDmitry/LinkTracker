using LinkTracker.Bot.Services;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Telegram.Bot;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Services;

public class BotUpdateServiceTests
{
    private readonly ITelegramBotClient _botClient = Substitute.For<ITelegramBotClient>();
    private readonly BotUpdateService _sut;

    public BotUpdateServiceTests()
    {
        _sut = new BotUpdateService(_botClient, NullLogger<BotUpdateService>.Instance);
    }

    private static LinkUpdate CreateValidUpdate(long[] chatIds) =>
        new(1, new Uri("https://github.com/user/repo"), "New commit in master", chatIds);

    [Fact]
    public async Task ProcessUpdateAsync_ValidUpdate_SendsMessageToAllChats_AndReturnsSuccess()
    {
        var update = CreateValidUpdate([100, 200, 300]);

        var result = await _sut.ProcessUpdateAsync(update);

        Assert.True(result.IsSuccess);

        await _botClient.Received(3)
            .SendRequest(Arg.Any<IRequest<Message>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessUpdateAsync_EmptyChatIds_ReturnsValidationError()
    {
        var update = CreateValidUpdate([]);

        var result = await _sut.ProcessUpdateAsync(update);

        Assert.True(result.IsFailure);
        var error = result.Error.First();
        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal("tgChatIds", error.InvalidField);
    }

    [Fact]
    public async Task ProcessUpdateAsync_SendFails_ReturnsFailure_AndStopsSending()
    {
        _botClient.SendRequest(Arg.Any<IRequest<Message>>(), Arg.Any<CancellationToken>())
            .ThrowsAsyncForAnyArgs(new Exception("Chat not found"));

        var update = CreateValidUpdate([100, 200]);

        var result = await _sut.ProcessUpdateAsync(update);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Failure, result.Error.First().Type);

        await _botClient.Received(1)
            .SendRequest(Arg.Any<IRequest<Message>>(), Arg.Any<CancellationToken>());
    }
}
