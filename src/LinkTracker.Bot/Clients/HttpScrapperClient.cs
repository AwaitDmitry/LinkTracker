using System.Net;
using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;

namespace LinkTracker.Bot.Clients;


public class HttpScrapperClient : IScrapperClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<HttpScrapperClient> _logger;

    public HttpScrapperClient(HttpClient httpClient, ILogger<HttpScrapperClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<UnitResult<Failure>> RegisterChatAsync(long chatId, CancellationToken ct = default)
    {
        var response = await _httpClient.PostAsync($"/tg-chat/{chatId}", null, ct);

        if (response.IsSuccessStatusCode)
        {
            return UnitResult.Success<Failure>();
        }

        return await ReadFailureAsync(response, ct);
    }

    public async Task<UnitResult<Failure>> DeleteChatAsync(long chatId, CancellationToken ct = default)
    {
        var response = await _httpClient.DeleteAsync($"/tg-chat/{chatId}", ct);

        if (response.IsSuccessStatusCode)
        {
            return UnitResult.Success<Failure>();
        }

        return await ReadFailureAsync(response, ct);
    }

    public async Task<Result<ListLinksResponse, Failure>> GetLinksAsync(long chatId, CancellationToken ct = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/links");
        request.Headers.TryAddWithoutValidation("Tg-Chat-Id", chatId.ToString());

        var response = await _httpClient.SendAsync(request, ct);

        if (response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadFromJsonAsync<ListLinksResponse>(ct);
            return body!;
        }

        return await ReadFailureAsync(response, ct);
    }

    public async Task<Result<LinkResponse, Failure>> AddLinkAsync(
        long chatId,
        AddLinkRequest addLinkRequest,
        CancellationToken ct = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/links")
        {
            Content = JsonContent.Create(addLinkRequest),
        };
        request.Headers.TryAddWithoutValidation("Tg-Chat-Id", chatId.ToString());

        var response = await _httpClient.SendAsync(request, ct);

        if (response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadFromJsonAsync<LinkResponse>(ct);
            return body!;
        }

        return await ReadFailureAsync(response, ct);
    }

    public async Task<Result<LinkResponse, Failure>> RemoveLinkAsync(
        long chatId,
        RemoveLinkRequest removeLinkRequest,
        CancellationToken ct = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, "/links")
        {
            Content = JsonContent.Create(removeLinkRequest),
        };
        request.Headers.TryAddWithoutValidation("Tg-Chat-Id", chatId.ToString());

        var response = await _httpClient.SendAsync(request, ct);

        if (response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadFromJsonAsync<LinkResponse>(ct);
            return body!;
        }

        return await ReadFailureAsync(response, ct);
    }

    private async Task<Failure> ReadFailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var errors = await response.Content.ReadFromJsonAsync<Error[]>(ct);
            if (errors is { Length: > 0 })
            {
                return new Failure(errors);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось десериализовать ошибки от Scrapper");
        }

        var defaultMessage = $"Scrapper вернул ошибку с кодом {(int)response.StatusCode}";

        return response.StatusCode switch
        {
            HttpStatusCode.NotFound => Error.NotFound(null, defaultMessage),
            HttpStatusCode.Conflict => Error.Conflict(null, defaultMessage),
            HttpStatusCode.BadRequest => Error.Validation(null, defaultMessage),
            HttpStatusCode.Forbidden => Error.Forbidden(null, defaultMessage),
            HttpStatusCode.Unauthorized => Error.Unauthorized(null, defaultMessage),
            _ => Error.Failure(null, defaultMessage),
        };
    }
}
