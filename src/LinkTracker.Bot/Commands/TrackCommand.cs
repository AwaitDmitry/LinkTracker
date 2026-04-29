using LinkTracker.Bot.StateMachine;
using LinkTracker.Bot.States;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class TrackCommand : IBotCommand
{
    private readonly ILogger<TrackCommand> _logger;

    public TrackCommand(ILogger<TrackCommand> logger)
    {
        _logger = logger;
    }

    public string Name => "/track";

    public string Description => "Начать отслеживание ссылки";

    public async Task<string?> ExecuteAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        await fsm.SetStateAsync(TrackStates.WaitingForLink, ct);

        _logger.LogInformation("Track dialog started, transitioning to {FsmState}", TrackStates.WaitingForLink);

        return "Отправьте ссылку для отслеживания:";
    }
}
