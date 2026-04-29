namespace LinkTracker.Shared.Contracts;

public record ListLinksResponse(
    IReadOnlyList<LinkResponse> Links,

    int Size
);
