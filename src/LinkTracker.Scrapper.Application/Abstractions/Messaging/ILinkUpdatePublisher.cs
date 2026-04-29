using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Abstractions.Messaging;

public interface ILinkUpdatePublisher
{
    Task<UnitResult<Failure>> PublishAsync(
        LinkUpdatePublishRequest request,
        CancellationToken ct = default);

    Task<UnitResult<Failure>> PublishAsync(
        OutboxMessage message,
        CancellationToken ct = default);
}
