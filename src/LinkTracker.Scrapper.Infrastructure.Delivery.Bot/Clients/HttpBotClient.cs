using System.Net;
using System.Net.Http.Json;
using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;

public class HttpBotClient : IBotClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<HttpBotClient> _logger;

    public HttpBotClient(HttpClient httpClient, NullLogger<HttpBotClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<UnitResult<Failure>> SendUpdateAsync(LinkUpdate update, CancellationToken ct = default)
    {
        var response = await _httpClient.PostAsJsonAsync("/updates", update, ct);

        if (response.IsSuccessStatusCode)
        {
            return UnitResult.Success<Failure>();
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
            _logger.LogWarning(ex, "Не удалось десериализовать ошибки от Bot");
        }

        var defaultMessage = $"Bot вернул ошибку с кодом {(int)response.StatusCode}";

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
