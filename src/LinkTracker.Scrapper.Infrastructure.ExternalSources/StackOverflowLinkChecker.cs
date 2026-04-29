using System.Net.Http.Json;
using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Clients;
using LinkTracker.Scrapper.Application.ClientResponses;
using LinkTracker.Scrapper.Application.Helpers;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Scrapper.Infrastructure.ExternalSources.Configuration;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Infrastructure.ExternalSources;

public class StackOverflowLinkChecker : ILinkChecker
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<StackOverflowLinkChecker> _logger;

    public StackOverflowLinkChecker(
        HttpClient httpClient,
        IOptions<ExternalApiSettings> settings,
        ILogger<StackOverflowLinkChecker> logger)
    {
        _httpClient = httpClient;
        _logger = logger;

        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("LinkTracker-Scrapper/1.0");
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        var key = settings.Value.StackExchange.Key;
        if (!string.IsNullOrWhiteSpace(key))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);
        }
    }

    public bool CanHandle(Uri url)
    {
        return url.Scheme is "http" or "https"
               && url.Host.Contains("stackoverflow.com", StringComparison.OrdinalIgnoreCase)
               && TryParseQuestionId(url, out _);
    }

    public async Task<Result<IReadOnlyList<LinkUpdateInfo>, Failure>> GetUpdatesAsync(
        Uri url, DateTime since, CancellationToken ct = default)
    {
        if (!TryParseQuestionId(url, out var questionId))
        {
            return Result.Failure<IReadOnlyList<LinkUpdateInfo>, Failure>(
                Error.Validation(null, $"Не удалось распарсить question_id из URL: {url}"));
        }

        try
        {
            var unixSince = since > DateTime.UnixEpoch
                ? new DateTimeOffset(since, TimeSpan.Zero).ToUnixTimeSeconds()
                : 0;

            var questionResponse = await _httpClient.GetAsync(
                $"/2.3/questions/{questionId}?site=stackoverflow", ct);

            if (!questionResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("StackOverflow API вернул {StatusCode} для {Url}",
                    (int)questionResponse.StatusCode, url);
                return Result.Failure<IReadOnlyList<LinkUpdateInfo>, Failure>(
                    Error.Failure(null, $"StackOverflow API вернул {(int)questionResponse.StatusCode} для {url}"));
            }

            var questionBody = await questionResponse.Content.ReadFromJsonAsync<StackOverflowQuestionResponse>(ct);
            var questionTitle = questionBody?.Items is { Count: > 0 }
                ? questionBody.Items[0].Title
                : "Вопрос";

            var answersResponse = await _httpClient.GetAsync(
                $"/2.3/questions/{questionId}/answers?site=stackoverflow&filter=withbody&sort=creation&fromdate={unixSince}", ct);

            var updates = new List<LinkUpdateInfo>();

            if (answersResponse.IsSuccessStatusCode)
            {
                var answersBody = await answersResponse.Content.ReadFromJsonAsync<StackOverflowAnswerResponse>(ct);

                if (answersBody?.Items is not null)
                {
                    updates.AddRange(answersBody.Items
                        .Where(a => DateTimeOffset.FromUnixTimeSeconds(a.CreationDate).UtcDateTime > since)
                        .Select(a => new LinkUpdateInfo(
                            questionTitle,
                            a.Owner.DisplayName,
                            DateTimeOffset.FromUnixTimeSeconds(a.CreationDate).UtcDateTime,
                            StringHelpers.TruncatePreview(a.Body),
                            LinkUpdateType.NewAnswer)));
                }
            }

            var commentsResponse = await _httpClient.GetAsync(
                $"/2.3/questions/{questionId}/comments?site=stackoverflow&filter=withbody&sort=creation&fromdate={unixSince}", ct);

            if (commentsResponse.IsSuccessStatusCode)
            {
                var commentsBody = await commentsResponse.Content.ReadFromJsonAsync<StackOverflowCommentResponse>(ct);

                if (commentsBody?.Items is not null)
                {
                    updates.AddRange(commentsBody.Items
                        .Where(c => DateTimeOffset.FromUnixTimeSeconds(c.CreationDate).UtcDateTime > since)
                        .Select(c => new LinkUpdateInfo(
                            questionTitle,
                            c.Owner.DisplayName,
                            DateTimeOffset.FromUnixTimeSeconds(c.CreationDate).UtcDateTime,
                            StringHelpers.TruncatePreview(c.Body),
                            LinkUpdateType.NewComment)));
                }
            }

            _logger.LogInformation("StackOverflow question {QuestionId}: найдено {Count} обновлений с {Since}",
                questionId, updates.Count, since);

            return updates;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при запросе к StackOverflow API для {Url}", url);
            return Result.Failure<IReadOnlyList<LinkUpdateInfo>, Failure>(
                Error.Failure(null, $"Ошибка при запросе к StackOverflow API: {ex.Message}"));
        }
    }

    private static bool TryParseQuestionId(Uri url, out long questionId)
    {
        questionId = 0;

        var segments = url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        for (var i = 0; i < segments.Length; i++)
        {
            if (string.Equals(segments[i], "questions", StringComparison.OrdinalIgnoreCase)
                && i + 1 < segments.Length
                && long.TryParse(segments[i + 1], out questionId))
            {
                return true;
            }
        }

        return false;
    }
}
