using CSharpFunctionalExtensions;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Bot.Inbox;

public interface IInboxDispatchProcessor
{
    Task<UnitResult<Failure>> DispatchPendingMessagesAsync(CancellationToken ct = default);
}
