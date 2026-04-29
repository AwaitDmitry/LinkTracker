using LinkTracker.Bot.StateMachine;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class CancelCommand : IBotCommand
{
    private readonly ILogger<CancelCommand> _logger;

    public CancelCommand(ILogger<CancelCommand> logger)
    {
        _logger = logger;
    }

    public string Name => "/cancel";

    public string Description => "Отменить текущую операцию";

    public async Task<string?> ExecuteAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        var state = await fsm.GetStateAsync(ct);
        if (state is not null)
        {
            await fsm.ClearAsync(ct);
            _logger.LogInformation("Operation cancelled, was in {FsmState}", state);
            return "Операция отменена.";
        }

        _logger.LogDebug("Cancel requested but no active operation");
        return "Нет активной операции для отмены.";
    }
}
