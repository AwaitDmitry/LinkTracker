using LinkTracker.Scrapper.Application.Models;

namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface ILinkScanService
{
    Task<LinkScanBatch> ScanAsync(CancellationToken ct = default);
}
