using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Extensions;
using LinkTracker.Bot.StateMachine;
using LinkTracker.Shared.Contracts;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class UntrackCommand : IBotCommand
{
    private readonly IScrapperClient _scrapperClient;
    private readonly ILogger<UntrackCommand> _logger;

    public UntrackCommand(IScrapperClient scrapperClient, ILogger<UntrackCommand> logger)
    {
        _scrapperClient = scrapperClient;
        _logger = logger;
    }

    public string Name => "/untrack";

    public string Description => "Прекратить отслеживание ссылки";

    public async Task<string?> ExecuteAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        var parts = message.Text?.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

        if (parts is null || parts.Length < 2 || !Uri.TryCreate(parts[1].Trim(), UriKind.Absolute, out var uri))
        {
            return "Использование: /untrack <ссылка>\nПример: /untrack https://github.com/user/repo";
        }

        var result = await _scrapperClient.RemoveLinkAsync(
            message.Chat.Id,
            new RemoveLinkRequest(uri),
            ct);

        if (result.IsFailure)
        {
            _logger.LogWarning("Failed to remove link {Url}: {Error}", uri, result.Error.ToUserMessage());
            return $"Не удалось удалить ссылку. {result.Error.ToUserMessage()}";
        }

        _logger.LogInformation("Link removed: {Url}", uri);
        return $"Ссылка {uri} удалена из отслеживания.";
    }
}
