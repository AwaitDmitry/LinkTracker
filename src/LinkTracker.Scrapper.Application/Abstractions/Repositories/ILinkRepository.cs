using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Abstractions.Repositories;

public interface ILinkRepository
{
    Task<Result<TrackedLink, Failure>> AddAsync(long chatId, Uri link, IReadOnlyList<long> tagIds, CancellationToken ct = default);

    Task<Result<TrackedLink, Failure>> RemoveAsync(long chatId, Uri link, CancellationToken ct = default);

    Task<Result<IReadOnlyList<TrackedLink>, Failure>> GetAllAsync(long chatId, CancellationToken ct = default);

    Task<Result<IReadOnlyList<TrackedLink>, Failure>> GetAllAsync(long chatId, int offset, int limit, CancellationToken ct = default);

    Task<IReadOnlyList<(TrackedLink Link, IReadOnlyList<long> ChatIds)>> GetLinksToCheckAsync(int batchSize, CancellationToken ct = default);

    Task UpdateLastCheckedAsync(long linkId, DateTime lastUpdatedAt, CancellationToken ct = default);

    Task RemoveAllByChatAsync(long chatId, CancellationToken ct = default);
}
