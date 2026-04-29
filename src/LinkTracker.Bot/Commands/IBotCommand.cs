using LinkTracker.Bot.StateMachine;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public interface IBotCommand
{
    string Name { get; }

    string Description { get; }

    Task<string?> ExecuteAsync(Message message, IFsmContext fsm, CancellationToken ct);
}
