using LinkTracker.Bot.Commands;
using LinkTracker.Bot.StateMachine;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class HelpCommandTests
{
    private readonly IFsmContext _fsmContext = Substitute.For<IFsmContext>();

    private static Message CreateMessage(long chatId = 42, string text = "/help")
    {
        return new Message
        {
            Text = text,
            Chat = new Chat { Id = chatId }
        };
    }

    private static HelpCommand CreateSut(params IBotCommand[] commands)
    {
        var registry = new BotCommandRegistry(commands);
        var lazyRegistry = new Lazy<IBotCommandRegistry>(() => registry);
        return new HelpCommand(lazyRegistry, NullLogger<HelpCommand>.Instance);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsAllRegisteredCommands()
    {
        var sut = CreateSut(
            CreateMockCommand("/start", "Начало работы"),
            CreateMockCommand("/help", "Список доступных команд"));

        var response = await sut.ExecuteAsync(CreateMessage(), _fsmContext, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Contains("/start", response);
        Assert.Contains("Начало работы", response);
        Assert.Contains("/help", response);
        Assert.Contains("Список доступных команд", response);
    }

    [Fact]
    public async Task ExecuteAsync_FormatsCommandsNormally()
    {
        var sut = CreateSut(CreateMockCommand("/test", "Описание теста"));

        var response = await sut.ExecuteAsync(CreateMessage(), _fsmContext, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Contains("/test — Описание теста", response);
        Assert.StartsWith("Доступные команды:", response);
    }

    private static IBotCommand CreateMockCommand(string name, string description)
    {
        var mock = Substitute.For<IBotCommand>();
        mock.Name.Returns(name);
        mock.Description.Returns(description);
        return mock;
    }
}
