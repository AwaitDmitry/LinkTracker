using System.Collections.Concurrent;
using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Bot.Clients;

public class StubScrapperClient : IScrapperClient
{
    private readonly ConcurrentDictionary<long, List<LinkResponse>> _links = new();
    private long _nextId = 1;

    public Task<UnitResult<Failure>> RegisterChatAsync(long chatId, CancellationToken ct = default)
    {
        if (!_links.TryAdd(chatId, []))
        {
            return Task.FromResult(UnitResult.Failure(
                Error.Conflict(null, $"Чат {chatId} уже существует")));
        }

        return Task.FromResult(UnitResult.Success<Failure>());
    }

    public Task<UnitResult<Failure>> DeleteChatAsync(long chatId, CancellationToken ct = default)
    {
        if (!_links.TryRemove(chatId, out _))
        {
            return Task.FromResult(UnitResult.Failure(
                Error.NotFound(null, $"Чат {chatId} не найден")));
        }

        return Task.FromResult(UnitResult.Success<Failure>());
    }

    public Task<Result<ListLinksResponse, Failure>> GetLinksAsync(long chatId, CancellationToken ct = default)
    {
        var links = _links.GetValueOrDefault(chatId, []);
        var response = new ListLinksResponse(links, links.Count);
        return Task.FromResult(Result.Success<ListLinksResponse, Failure>(response));
    }

    public Task<Result<LinkResponse, Failure>> AddLinkAsync(long chatId, AddLinkRequest request, CancellationToken ct = default)
    {
        var links = _links.GetOrAdd(chatId, _ => []);

        if (links.Any(l => l.Url == request.Link))
        {
            return Task.FromResult(Result.Failure<LinkResponse, Failure>(
                Error.Conflict(null, "Ссылка уже отслеживается")));
        }

        var link = new LinkResponse
        (
            Interlocked.Increment(ref _nextId),
            request.Link,
            request.Tags
        );

        links.Add(link);

        return Task.FromResult(Result.Success<LinkResponse, Failure>(link));
    }

    public Task<Result<LinkResponse, Failure>> RemoveLinkAsync(long chatId, RemoveLinkRequest request, CancellationToken ct = default)
    {
        if (!_links.TryGetValue(chatId, out var links))
        {
            return Task.FromResult(Result.Failure<LinkResponse, Failure>(
                Error.NotFound(null, "Чат не найден")));
        }

        var link = links.FirstOrDefault(l => l.Url == request.Link);
        if (link is null)
        {
            return Task.FromResult(Result.Failure<LinkResponse, Failure>(
                Error.NotFound(null, "Ссылка не найдена")));
        }

        links.Remove(link);
        return Task.FromResult(Result.Success<LinkResponse, Failure>(link));
    }
}
