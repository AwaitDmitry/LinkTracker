using CSharpFunctionalExtensions;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Bot.Inbox;

public interface IDlqPublisher
{
    Task<UnitResult<Failure>> PublishAsync(DlqPublishRequest request, CancellationToken ct = default);
}
