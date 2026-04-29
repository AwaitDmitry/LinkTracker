using System.Net.Sockets;
using LinkTracker.Bot.Commands;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Services;

public class BotUpdateHandler : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly CommandDispatcher _dispatcher;
    private readonly IEnumerable<IBotCommand> _commands;
    private readonly ILogger<BotUpdateHandler> _logger;

    private readonly LinkPreviewOptions _linkPreviewOptions = new LinkPreviewOptions { IsDisabled = true };

    private static readonly ReceiverOptions ReceiverOptions = new()
    {
        AllowedUpdates = [UpdateType.Message],
        DropPendingUpdates = true
    };

    public BotUpdateHandler(
        ITelegramBotClient botClient,
        CommandDispatcher dispatcher,
        IEnumerable<IBotCommand> commands,
        ILogger<BotUpdateHandler> logger)
    {
        _botClient = botClient;
        _dispatcher = dispatcher;
        _commands = commands;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await RegisterCommandsAsync(ct);

        _logger.LogInformation("Bot polling started");

        await _botClient.ReceiveAsync(
            updateHandler: HandleUpdateAsync,
            errorHandler: HandleErrorAsync,
            receiverOptions: ReceiverOptions,
            cancellationToken: ct);

        _logger.LogInformation("Bot polling stopped");
    }

    private async Task RegisterCommandsAsync(CancellationToken ct)
    {
        var botCommands = _commands
            .Select(cmd => new BotCommand
            {
                Command = cmd.Name.TrimStart('/'),
                Description = cmd.Description
            })
            .ToArray();

        await _botClient.SetMyCommands(botCommands, scope: new BotCommandScopeAllPrivateChats(), cancellationToken: ct);

        _logger.LogInformation("Bot commands registered: {Count}", botCommands.Length);
    }

    private async Task HandleUpdateAsync(
        ITelegramBotClient botClient,
        Update update,
        CancellationToken ct)
    {
        if (update.Message?.Text is null)
        {
            return;
        }

        using (_logger.BeginScope(
            "ChatId={ChatId}, UserId={UserId}, Username={Username}, UpdateId={UpdateId}",
            update.Message.Chat.Id,
            update.Message.From?.Id,
            update.Message.From?.Username,
            update.Id))
        {
            await HandleMessageAsync(update.Message, ct);
        }
    }

    private Task HandleErrorAsync(
        ITelegramBotClient botClient,
        Exception exception,
        CancellationToken ct)
    {
        if (exception is RequestException { InnerException: HttpRequestException { InnerException: SocketException } })
        {
            _logger.LogWarning("Polling network error: {Message}", exception.InnerException!.Message);
        }
        else
        {
            _logger.LogError(exception, "Polling error");
        }

        return Task.CompletedTask;
    }

    private async Task HandleMessageAsync(Message message, CancellationToken ct)
    {
        _logger.LogInformation("Received message: {Text}", message.Text);

        try
        {
            var response = await _dispatcher.DispatchAsync(message, ct);

            if (response is null)
            {
                return;
            }

            await _botClient.SendMessage(
                message.Chat.Id,
                response,
                linkPreviewOptions: _linkPreviewOptions,
                cancellationToken: ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling message");
        }
    }
}
