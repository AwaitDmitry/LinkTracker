using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Bot.Services;

public interface IBotUpdateService
{
    Task<UnitResult<Failure>> ProcessUpdateAsync(LinkUpdate update, CancellationToken ct = default);
}
