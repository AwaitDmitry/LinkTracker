using LinkTracker.Scrapper.Domain.Enums;

namespace LinkTracker.Scrapper.Domain.Models;

public record LinkUpdateInfo(
    string Title,
    string Author,
    DateTime CreatedAt,
    string Preview,
    LinkUpdateType Type
);
