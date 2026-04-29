using CSharpFunctionalExtensions;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Abstractions.Repositories;

public interface ITagRepository
{
    Task<IReadOnlyList<string>> GetAllAsync(CancellationToken ct = default);

    Task<IReadOnlyList<string>> GetByLinkIdAsync(long linkId, long chatId, CancellationToken ct = default);

    Task<UnitResult<Failure>> AddAsync(long linkId, long chatId, string tagName, CancellationToken ct = default);

    Task<UnitResult<Failure>> RemoveAsync(long linkId, long chatId, string tagName, CancellationToken ct = default);

    Task<IReadOnlyList<long>> ResolveTagIdsAsync(IReadOnlyList<string> tagNames, CancellationToken ct = default);
}
