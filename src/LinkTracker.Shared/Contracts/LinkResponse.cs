namespace LinkTracker.Shared.Contracts;

public record LinkResponse(
    long Id,

    Uri Url,

    IReadOnlyList<string> Tags
);
