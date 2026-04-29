using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Models;

public record LinkScanItemResult(
    long LinkId,
    Uri Url,
    IReadOnlyList<long> ChatIds,
    LinkScanOutcomeKind OutcomeKind,
    DateTime LastUpdatedAt,
    IReadOnlyList<LinkUpdateInfo> Updates,
    Error? Error);
