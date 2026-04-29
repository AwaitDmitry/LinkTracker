using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Scrapper.Application.Abstractions.Execution;

public interface ILinkService
{
    Task<UnitResult<Failure>> RegisterChatAsync(long chatId, CancellationToken ct = default);

    Task<UnitResult<Failure>> DeleteChatAsync(long chatId, CancellationToken ct = default);

    Task<Result<ListLinksResponse, Failure>> GetLinksAsync(long chatId, CancellationToken ct = default);

    Task<Result<LinkResponse, Failure>> AddLinkAsync(long chatId, AddLinkRequest request, CancellationToken ct = default);

    Task<Result<LinkResponse, Failure>> RemoveLinkAsync(long chatId, RemoveLinkRequest request, CancellationToken ct = default);
}
