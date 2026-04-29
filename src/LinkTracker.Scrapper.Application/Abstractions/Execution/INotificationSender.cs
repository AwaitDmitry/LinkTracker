using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface INotificationSender
{
    Task<UnitResult<Failure>> SendUpdatesAsync(
        long linkId,
        Uri url,
        IReadOnlyList<long> chatIds,
        IReadOnlyList<LinkUpdateInfo> updates,
        CancellationToken ct = default);

    Task<UnitResult<Failure>> SendErrorReportAsync(
        long linkId,
        long chatId,
        Uri url,
        Error error,
        CancellationToken ct = default);
}
