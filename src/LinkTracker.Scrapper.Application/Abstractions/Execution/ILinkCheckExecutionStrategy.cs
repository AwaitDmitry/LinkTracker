using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface ILinkCheckExecutionStrategy
{
    Task<LinkCheckExecutionSummary> ExecuteAsync(CancellationToken ct = default);
}
