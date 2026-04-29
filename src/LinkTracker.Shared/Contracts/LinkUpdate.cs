namespace LinkTracker.Shared.Contracts;

public record LinkUpdate(
    long Id,

    Uri Url,

    string Description,

    IReadOnlyList<long> TgChatIds
);
