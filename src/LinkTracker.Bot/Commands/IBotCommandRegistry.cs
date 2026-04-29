using CSharpFunctionalExtensions;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Bot.Commands;

public interface IBotCommandRegistry
{
    IEnumerable<IBotCommand> Commands { get; }

    Result<IBotCommand, Failure> GetCommandByName(string name);
}