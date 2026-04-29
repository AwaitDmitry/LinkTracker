using System.Net;
using System.Text.RegularExpressions;

namespace LinkTracker.Scrapper.Application.Helpers;

public static class StringHelpers
{
    public static string TruncatePreview(string? text, int maxLength = 200)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string truncatedText = Regex.Replace(text, "<[^>]*>", string.Empty);

        truncatedText = WebUtility.HtmlDecode(truncatedText);

        truncatedText = Regex.Replace(truncatedText.Trim(), @"\s+", " ");

        if (truncatedText.Length <= maxLength)
        {
            return truncatedText;
        }

        int lastSpacePosition = truncatedText.LastIndexOf(' ', maxLength - 4);

        if (lastSpacePosition > 0)
        {
            return truncatedText[..lastSpacePosition] + "...";
        }

        return truncatedText[..maxLength] + "...";
    }
}
