using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Extensions;
using LinkTracker.Bot.StateMachine;
using LinkTracker.Shared.Errors;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class StartCommand : IBotCommand
{
    private readonly IScrapperClient _scrapperClient;
    private readonly ILogger<StartCommand> _logger;

    public StartCommand(IScrapperClient scrapperClient, ILogger<StartCommand> logger)
    {
        _scrapperClient = scrapperClient;
        _logger = logger;
    }

    public string Name => "/start";

    public string Description => "Начало работы";

    public async Task<string?> ExecuteAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        var chatId = message.Chat.Id;

        var result = await _scrapperClient.RegisterChatAsync(chatId, ct);

        if (result.IsFailure)
        {
            if (result.Error.Any(e => e.Type == ErrorType.Conflict))
            {
                _logger.LogDebug("Chat already registered");
            }
            else
            {
                _logger.LogWarning("Failed to register chat: {Error}", result.Error.ToUserMessage());
            }
        }
        else
        {
            _logger.LogInformation("Chat registered");
        }

        return "Добро пожаловать! Используйте /help, чтобы посмотреть доступные команды.";
    }
}
