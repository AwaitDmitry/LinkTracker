using LinkTracker.Bot.StateMachine;
using LinkTracker.Bot.States;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.StateHandlers;

public class WaitingForLinkHandler : IStateHandler
{
    private readonly ILogger<WaitingForLinkHandler> _logger;

    public WaitingForLinkHandler(ILogger<WaitingForLinkHandler> logger)
    {
        _logger = logger;
    }

    public State State => TrackStates.WaitingForLink;

    public async Task<string?> HandleAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        var text = message.Text?.Trim();

        if (string.IsNullOrEmpty(text)
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != "http" && uri.Scheme != "https"))
        {
            _logger.LogInformation("Invalid URL received: {Input}", text);
            return "Некорректная ссылка. Отправьте корректный URL (http или https):";
        }

        await fsm.SetDataAsync("link", text, ct);
        await fsm.SetStateAsync(TrackStates.WaitingForTags, ct);

        _logger.LogInformation("Link received: {Url}, changed state to {FsmState}", text, TrackStates.WaitingForTags);

        return "Введите теги через запятую или отправьте «-» чтобы пропустить:";
    }
}
