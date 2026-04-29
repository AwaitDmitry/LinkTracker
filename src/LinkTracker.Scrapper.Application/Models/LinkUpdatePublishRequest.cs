using LinkTracker.Shared.Contracts;

namespace LinkTracker.Scrapper.Application.Models;

public record LinkUpdatePublishRequest(
    LinkUpdate Notification,
    Guid IdempotencyKey,
    DateTimeOffset CreatedAt);
