using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Services;
using LinkTracker.Bot.StateMachine;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Services;

public class CommandDispatcherTests
{
    private readonly IBotCommand _startCommand;
    private readonly IBotCommand _helpCommand;
    private readonly CommandDispatcher _sut;

    public CommandDispatcherTests()
    {
        _startCommand = Substitute.For<IBotCommand>();
        _startCommand.Name.Returns("/start");

        _helpCommand = Substitute.For<IBotCommand>();
        _helpCommand.Name.Returns("/help");

        var registry = new BotCommandRegistry(new[] { _startCommand, _helpCommand });
        var stateHandlers = Enumerable.Empty<IStateHandler>();
        var stateRepository = new InMemoryStateRepository();

        _sut = new CommandDispatcher(
            registry,
            stateHandlers,
            stateRepository,
            NullLogger<CommandDispatcher>.Instance);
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
    public async Task DispatchAsync_KnownCommand_DelegatesToCommand()
    {
        _startCommand.ExecuteAsync(Arg.Any<Message>(), Arg.Any<IFsmContext>(), Arg.Any<CancellationToken>())
            .Returns("Привет!");

        var response = await _sut.DispatchAsync(CreateMessage(text: "/start"), CancellationToken.None);

        Assert.Equal("Привет!", response);
    }

    [Fact]
    public async Task DispatchAsync_HelpCommand_DelegatesToHelp()
    {
        _helpCommand.ExecuteAsync(Arg.Any<Message>(), Arg.Any<IFsmContext>(), Arg.Any<CancellationToken>())
            .Returns("Список команд");

        var response = await _sut.DispatchAsync(CreateMessage(text: "/help"), CancellationToken.None);

        Assert.Equal("Список команд", response);
    }

    [Fact]
    public async Task DispatchAsync_UnknownCommand_ReturnsError()
    {
        var response = await _sut.DispatchAsync(CreateMessage(text: "/unknown"), CancellationToken.None);

        Assert.NotNull(response);
        Assert.Contains("/help", response);
    }

    [Fact]
    public async Task DispatchAsync_PlainText_ReturnsUnknownMessage()
    {
        var response = await _sut.DispatchAsync(CreateMessage(text: "просто текст"), CancellationToken.None);

        Assert.NotNull(response);
        Assert.Contains("/help", response);
    }
}
