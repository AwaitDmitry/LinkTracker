using Telegram.Bot.Types;

namespace LinkTracker.Bot.StateMachine;

public interface IStateHandler
{
    State State { get; }

    Task<string?> HandleAsync(Message message, IFsmContext fsm, CancellationToken ct);
}
