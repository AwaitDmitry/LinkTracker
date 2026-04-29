using LinkTracker.Bot.StateMachine;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class HelpCommand : IBotCommand
{
    private readonly Lazy<IBotCommandRegistry> _registryLazy;
    private readonly ILogger<HelpCommand> _logger;

    public HelpCommand(Lazy<IBotCommandRegistry> registryLazy, ILogger<HelpCommand> logger)
    {
        _registryLazy = registryLazy;
        _logger = logger;
    }

    public string Name => "/help";

    public string Description => "Список доступных команд";

    public async Task<string?> ExecuteAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        var registry = _registryLazy.Value;

        var lines = registry.Commands
            .Select(c => $"{c.Name} — {c.Description}");

        _logger.LogInformation("Help requested, available commands: {CommandCount}", registry.Commands.Count());

        return "Доступные команды:\n" + string.Join('\n', lines);
    }
}
