namespace LinkTracker.Bot.Inbox;

public static class InboxHeaderSerializer
{
    public static string[] Serialize(IReadOnlyDictionary<string, string> headers)
    {
        return headers
            .OrderBy(header => header.Key)
            .Select(header => $"{header.Key}_{header.Value}")
            .ToArray();
    }

    public static IReadOnlyDictionary<string, string> Deserialize(IEnumerable<string> serializedHeaders)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var serializedHeader in serializedHeaders)
        {
            if (string.IsNullOrWhiteSpace(serializedHeader))
            {
                continue;
            }

            var separatorIndex = serializedHeader.IndexOf('_');

            if (separatorIndex <= 0)
            {
                result[serializedHeader] = string.Empty;
                continue;
            }

            var key = serializedHeader[..separatorIndex];
            var value = serializedHeader[(separatorIndex + 1)..];
            result[key] = value;
        }

        return result;
    }
}
