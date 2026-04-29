using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Abstractions.Clients;

public interface ILinkChecker
{
    bool CanHandle(Uri url);

    Task<Result<IReadOnlyList<LinkUpdateInfo>, Failure>> GetUpdatesAsync(
        Uri url, DateTime since, CancellationToken ct = default);
}
