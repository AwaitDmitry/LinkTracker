using CSharpFunctionalExtensions;
using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.StateMachine;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class StartCommandTests
{
    private readonly IScrapperClient _scrapperClient = Substitute.For<IScrapperClient>();
    private readonly IFsmContext _fsmContext = Substitute.For<IFsmContext>();
    private readonly StartCommand _sut;

    public StartCommandTests()
    {
        _sut = new StartCommand(_scrapperClient, NullLogger<StartCommand>.Instance);
    }

    private static Message CreateMessage(long chatId = 42, string text = "/start")
    {
        return new Message
        {
            Text = text,
            Chat = new Chat { Id = chatId }
        };
    }

    [Fact]
    public async Task ExecuteAsync_NewChat_ReturnsWelcomeAndRegisters()
    {
        var message = CreateMessage(chatId: 100);
        _scrapperClient.RegisterChatAsync(100, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Success<Failure>());

        var response = await _sut.ExecuteAsync(message, _fsmContext, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Contains("/help", response);
        await _scrapperClient.Received(1).RegisterChatAsync(100, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ExistingChat_ReturnsWelcome()
    {
        var message = CreateMessage(chatId: 200);
        _scrapperClient.RegisterChatAsync(200, Arg.Any<CancellationToken>())
            .Returns(UnitResult.Failure(Error.Conflict(null, "Chat already exists")));

        var response = await _sut.ExecuteAsync(message, _fsmContext, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Contains("/help", response);
    }
}
