namespace LinkTracker.Shared.Contracts;

public record AddLinkRequest(Uri Link, IReadOnlyList<string> Tags);
