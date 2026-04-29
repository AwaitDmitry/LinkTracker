using System.Text;
using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Extensions;
using LinkTracker.Bot.StateMachine;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class ListCommand : IBotCommand
{
    private readonly IScrapperClient _scrapperClient;
    private readonly ILogger<ListCommand> _logger;

    public ListCommand(IScrapperClient scrapperClient, ILogger<ListCommand> logger)
    {
        _scrapperClient = scrapperClient;
        _logger = logger;
    }

    public string Name => "/list";

    public string Description => "Список отслеживаемых ссылок";

    public async Task<string?> ExecuteAsync(Message message, IFsmContext fsm, CancellationToken ct)
    {
        var parts = message.Text?.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var tagFilter = parts is { Length: > 1 } ? parts[1].Trim() : null;

        var result = await _scrapperClient.GetLinksAsync(message.Chat.Id, ct);

        if (result.IsFailure)
        {
            _logger.LogWarning("Failed to get links: {Error}", result.Error.ToUserMessage());
            return "Не удалось получить список ссылок.";
        }

        var links = result.Value.Links;
        if (!string.IsNullOrEmpty(tagFilter))
        {
            links = links
                .Where(l => l.Tags.Contains(tagFilter, StringComparer.OrdinalIgnoreCase))
                .ToList();
        }

        _logger.LogInformation("Links retrieved: {Count}, TagFilter: {TagFilter}", links.Count, tagFilter ?? "none");

        if (links.Count == 0)
        {
            return tagFilter is not null
                ? $"Нет отслеживаемых ссылок с тегом \"{tagFilter}\"."
                : "У вас нет отслеживаемых ссылок.";
        }

        var sb = new StringBuilder("Отслеживаемые ссылки:\n\n");
        foreach (var link in links)
        {
            sb.AppendLine($"- {link.Url}");
            if (link.Tags.Count > 0)
            {
                sb.AppendLine($"  Теги: {string.Join(", ", link.Tags)}");
            }
        }

        return sb.ToString();
    }
}
