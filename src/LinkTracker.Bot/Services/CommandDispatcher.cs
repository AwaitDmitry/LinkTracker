using Telegram.Bot.Types;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.StateMachine;

namespace LinkTracker.Bot.Services;

public class CommandDispatcher
{
    private const string UnknownCommandMessage =
        "Неизвестная команда. Воспользуйтесь /help, чтобы посмотреть список доступных команд.";

    private readonly IBotCommandRegistry _registry;
    private readonly IEnumerable<IStateHandler> _stateHandlers;
    private readonly IStateRepository _stateRepository;
    private readonly ILogger<CommandDispatcher> _logger;

    public CommandDispatcher(
        IBotCommandRegistry registry,
        IEnumerable<IStateHandler> stateHandlers,
        IStateRepository stateRepository,
        ILogger<CommandDispatcher> logger)
    {
        _registry = registry;
        _stateHandlers = stateHandlers;
        _stateRepository = stateRepository;
        _logger = logger;
    }

    public async Task<string?> DispatchAsync(Message message, CancellationToken ct)
    {
        var text = message.Text?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var chatId = message.Chat.Id;
        var fsm = new FsmContext(chatId, _stateRepository);
        var isCommand = text.StartsWith('/');

        if (isCommand)
        {
            return await HandleCommandAsync(message, text, fsm, ct);
        }

        return await HandleStateOrUnknownAsync(message, fsm, ct);
    }

    private async Task<string?> HandleCommandAsync(
        Message message, string text, IFsmContext fsm, CancellationToken ct)
    {
        var commandName = text.Split([' ', '@'], 2, StringSplitOptions.RemoveEmptyEntries)[0];

        var isCancel = commandName.Equals("/cancel", StringComparison.OrdinalIgnoreCase);

        if (!isCancel)
        {
            var currentState = await fsm.GetStateAsync(ct);
            if (currentState is not null)
            {
                await fsm.ClearAsync(ct);
                _logger.LogInformation("FSM state cleared due to command {Command}", commandName);
            }
        }

        var result = _registry.GetCommandByName(commandName);

        if (result.IsFailure)
        {
            _logger.LogWarning("Unknown command {Command}", commandName);
            return UnknownCommandMessage;
        }

        _logger.LogInformation("Dispatching command {Command}", commandName);
        return await result.Value.ExecuteAsync(message, fsm, ct);
    }

    private async Task<string?> HandleStateOrUnknownAsync(
        Message message, IFsmContext fsm, CancellationToken ct)
    {
        var state = await fsm.GetStateAsync(ct);

        if (state is not null)
        {
            using (_logger.BeginScope(new Dictionary<string, object>
            {
                ["FsmState"] = state.ToString(),
                ["FsmGroup"] = state.Group,
            }))
            {
                var handler = _stateHandlers.FirstOrDefault(h => h.State == state);

                if (handler is not null)
                {
                    _logger.LogInformation("Dispatching state handler");
                    return await handler.HandleAsync(message, fsm, ct);
                }

                _logger.LogCritical("No handler found for state {state}", state.ToString());
                await fsm.ClearAsync(ct);
                return "Произошла ошибка. Попробуйте снова.";
            }
        }

        return UnknownCommandMessage;
    }
}
