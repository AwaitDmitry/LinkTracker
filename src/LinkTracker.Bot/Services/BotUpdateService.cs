using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Services;

public class BotUpdateService : IBotUpdateService
{
    private readonly ITelegramBotClient _botClient;
    private readonly ILogger<BotUpdateService> _logger;

    private readonly LinkPreviewOptions _linkPreviewOptions = new LinkPreviewOptions { IsDisabled = true };

    public BotUpdateService(ITelegramBotClient botClient, ILogger<BotUpdateService> logger)
    {
        _botClient = botClient;
        _logger = logger;
    }

    public async Task<UnitResult<Failure>> ProcessUpdateAsync(LinkUpdate update, CancellationToken ct = default)
    {
        if (update.TgChatIds.Count == 0)
        {
            return Error.Validation(null, "Список чатов не может быть пустым", "tgChatIds").ToFailure();
        }

        var message = $"🔔 Обновление по ссылке:\n{update.Url}\n\n{update.Description}";

        foreach (var chatId in update.TgChatIds)
        {
            try
            {
                await _botClient.SendMessage(chatId, message, linkPreviewOptions: _linkPreviewOptions, cancellationToken: ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Не удалось отправить уведомление в чат {ChatId} по ссылке {Url}",
                    chatId,
                    update.Url);

                return Error.Failure(null, "Не удалось отправить уведомление");
            }
        }

        return UnitResult.Success<Failure>();
    }
}
