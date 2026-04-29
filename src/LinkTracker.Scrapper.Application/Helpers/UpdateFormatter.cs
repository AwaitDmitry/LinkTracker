using System.Text;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Helpers;

public static class UpdateFormatter
{
    public static string FormatUpdateDescription(LinkUpdateInfo update)
    {
        var sb = new StringBuilder();
        var typeLabel = GetTypeLabel(update.Type);

        sb.Append($"📌 {typeLabel}: {update.Title}\n");
        sb.Append($"👤 Автор: {update.Author}\n");
        sb.Append($"🕐 Время: {update.CreatedAt:dd.MM.yyyy HH:mm}");

        if (!string.IsNullOrEmpty(update.Preview))
        {
            sb.Append("\n\n👁️ Превью содержимого:");
            sb.Append($"\n{update.Preview}");
        }

        return sb.ToString();
    }

    public static string FormatErrorUpdateDescription(Error error)
    {
        return $"⚠️ Не удалось проверить ссылку: {error.Message}";
    }

    private static string GetTypeLabel(LinkUpdateType type) => type switch
    {
        LinkUpdateType.NewPullRequest => "PR",
        LinkUpdateType.NewIssue => "Issue",
        LinkUpdateType.NewAnswer => "Ответ",
        LinkUpdateType.NewComment => "Комментарий",
        _ => type.ToString(),
    };
}