using System.Transactions;
using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Clients;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging;

namespace LinkTracker.Scrapper.Application.Services.UseCases;

public class LinkService : ILinkService
{
    private readonly IChatRepository _chatRepository;
    private readonly ILinkRepository _linkRepository;
    private readonly ITagRepository _tagRepository;
    private readonly IEnumerable<ILinkChecker> _linkCheckers;
    private readonly ILogger<LinkService> _logger;

    public LinkService(
        IChatRepository chatRepository,
        ILinkRepository linkRepository,
        ITagRepository tagRepository,
        IEnumerable<ILinkChecker> linkCheckers,
        ILogger<LinkService> logger)
    {
        _chatRepository = chatRepository;
        _linkRepository = linkRepository;
        _tagRepository = tagRepository;
        _linkCheckers = linkCheckers;
        _logger = logger;
    }

    public async Task<UnitResult<Failure>> RegisterChatAsync(long chatId, CancellationToken ct = default)
    {
        var result = await _chatRepository.RegisterAsync(chatId, ct);

        if (result.IsFailure)
        {
            _logger.LogWarning("Failed to register chat {ChatId}: {Error}", chatId, result.Error.First().Message);
        }
        else
        {
            _logger.LogInformation("Chat registered: {ChatId}", chatId);
        }

        return result;
    }

    public async Task<UnitResult<Failure>> DeleteChatAsync(long chatId, CancellationToken ct = default)
    {
        using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

        var result = await _chatRepository.DeleteAsync(chatId, ct);

        if (result.IsFailure)
        {
            _logger.LogWarning("Failed to delete chat {ChatId}: {Error}", chatId, result.Error.First().Message);
            return result;
        }

        await _linkRepository.RemoveAllByChatAsync(chatId, ct);

        scope.Complete();

        _logger.LogInformation("Chat deleted: {ChatId}", chatId);

        return result;
    }

    public async Task<Result<ListLinksResponse, Failure>> GetLinksAsync(long chatId, CancellationToken ct = default)
    {
        await EnsureChatRegisteredAsync(chatId, ct);

        var result = await _linkRepository.GetAllAsync(chatId, ct);

        if (result.IsFailure)
        {
            return Result.Failure<ListLinksResponse, Failure>(result.Error);
        }

        var links = result.Value
            .Select(l => new LinkResponse(l.Id, l.Url, l.Tags.ToList()))
            .ToList();

        _logger.LogInformation("Links retrieved for chat {ChatId}: {Count}", chatId, links.Count);

        return new ListLinksResponse(links, links.Count);
    }

    public async Task<Result<LinkResponse, Failure>> AddLinkAsync(
        long chatId,
        AddLinkRequest request,
        CancellationToken ct = default)
    {
        await EnsureChatRegisteredAsync(chatId, ct);

        var checker = _linkCheckers.FirstOrDefault(c => c.CanHandle(request.Link));

        if (checker is null)
        {
            _logger.LogWarning("Unsupported link domain: {Url}", request.Link);
            return Result.Failure<LinkResponse, Failure>(
                Error.Validation(null, $"Ссылка не поддерживается. Поддерживаемые ресурсы: GitHub, StackOverflow"));
        }

        using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

        var tagIds = await _tagRepository.ResolveTagIdsAsync(request.Tags.ToList(), ct);
        var result = await _linkRepository.AddAsync(chatId, request.Link, tagIds, ct);

        if (result.IsFailure)
        {
            _logger.LogWarning("Failed to add link {Url} for chat {ChatId}: {Error}",
                request.Link, chatId, result.Error.First().Message);
            return Result.Failure<LinkResponse, Failure>(result.Error);
        }

        scope.Complete();

        var link = result.Value;

        _logger.LogInformation("Link added for chat {ChatId}: {Url}", chatId, request.Link);

        return new LinkResponse(link.Id, link.Url, link.Tags.ToList());
    }

    public async Task<Result<LinkResponse, Failure>> RemoveLinkAsync(
        long chatId,
        RemoveLinkRequest request,
        CancellationToken ct = default)
    {
        await EnsureChatRegisteredAsync(chatId, ct);

        using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

        var result = await _linkRepository.RemoveAsync(chatId, request.Link, ct);

        if (result.IsFailure)
        {
            _logger.LogWarning("Failed to remove link {Url} for chat {ChatId}: {Error}",
                request.Link, chatId, result.Error.First().Message);
            return Result.Failure<LinkResponse, Failure>(result.Error);
        }

        scope.Complete();

        var link = result.Value;

        _logger.LogInformation("Link removed for chat {ChatId}: {Url}", chatId, request.Link);

        return new LinkResponse(link.Id, link.Url, link.Tags.ToList());
    }

    private async Task EnsureChatRegisteredAsync(long chatId, CancellationToken ct)
    {
        if (!await _chatRepository.ExistsAsync(chatId, ct))
        {
            _logger.LogInformation("Chat {ChatId} not found, auto-registering", chatId);
            await _chatRepository.RegisterAsync(chatId, ct);
        }
    }
}
