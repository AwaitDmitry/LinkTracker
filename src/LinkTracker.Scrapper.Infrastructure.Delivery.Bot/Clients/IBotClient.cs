using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;

public interface IBotClient
{
    Task<UnitResult<Failure>> SendUpdateAsync(LinkUpdate update, CancellationToken ct = default);
}
