using CSharpFunctionalExtensions;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Abstractions.Repositories;

public interface IChatRepository
{
    Task<bool> ExistsAsync(long chatId, CancellationToken ct = default);

    Task<UnitResult<Failure>> RegisterAsync(long chatId, CancellationToken ct = default);

    Task<UnitResult<Failure>> DeleteAsync(long chatId, CancellationToken ct = default);

    Task<IReadOnlyList<long>> GetAllChatIdsAsync(CancellationToken ct = default);
}
