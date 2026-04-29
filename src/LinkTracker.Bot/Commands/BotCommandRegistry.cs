using CSharpFunctionalExtensions;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Bot.Commands;

public class BotCommandRegistry : IBotCommandRegistry
{
    private readonly IReadOnlyList<IBotCommand> _commands;

    public BotCommandRegistry(IEnumerable<IBotCommand> commands)
    {
        _commands = commands.ToList().AsReadOnly();
    }

    public IEnumerable<IBotCommand> Commands => _commands;

    public Result<IBotCommand, Failure> GetCommandByName(string name)
    {
        var command = _commands.FirstOrDefault(c =>
            string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

        if (command is null)
        {
            return Result.Failure<IBotCommand, Failure>(
                Error.NotFound(null, $"Команда '{name}' не найдена"));
        }

        return Result.Success<IBotCommand, Failure>(command);
    }
}