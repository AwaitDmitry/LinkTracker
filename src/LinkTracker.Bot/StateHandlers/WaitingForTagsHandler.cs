using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Extensions;
using LinkTracker.Bot.StateMachine;
using LinkTracker.Bot.States;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.StateHandlers;

public class WaitingForTagsHandler : IStateHandler
{
    private readonly IScrapperClient _scrapperClient;
    private readonly ILogger<WaitingForTagsHandler> _logger;

    public WaitingForTagsHandler(IScrapperClient scrapperClient, ILogger<WaitingForTagsHandler> logger)
    {
        _scrapperClient = scrapperClient;
        _logger = logger;
    }

    public State State => TrackStates.WaitingForTags;

    public async Task<string?> HandleAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        var text = message.Text?.Trim();
        var link = await fsm.GetDataAsync("link", ct);

        if (string.IsNullOrEmpty(link))
        {
            _logger.LogError("FSM data missing: link is empty, clearing state");
            await fsm.ClearAsync(ct);
            return "Произошла ошибка. Начните заново с /track.";
        }

        var tags = string.IsNullOrEmpty(text) || text == "-"
            ? new List<string>()
            : text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        var result = await _scrapperClient.AddLinkAsync(
            message.Chat.Id,
            new AddLinkRequest(new Uri(link), tags),
            ct);

        await fsm.ClearAsync(ct);

        if (result.IsFailure)
        {
            if (result.Error.Any(e => e.Type == ErrorType.Conflict))
            {
                _logger.LogInformation("Link already tracked: {Url}", link);
                return "Ссылка уже отслеживается.";
            }

            _logger.LogWarning("Failed to add link {Url}: {Error}", link, result.Error.ToUserMessage());
            return $"Не удалось добавить ссылку. {result.Error.ToUserMessage()}";
        }

        _logger.LogInformation("Link tracked: {Url}, Tags: {Tags}", link, string.Join(", ", tags));

        return tags.Count > 0
            ? $"Ссылка {link} добавлена для отслеживания.\nТеги: {string.Join(", ", tags)}"
            : $"Ссылка {link} добавлена для отслеживания.";
    }
}
