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

public class GitHubLinkChecker : ILinkChecker
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<GitHubLinkChecker> _logger;
    private readonly GitHubSettings _githubSettings;

    public GitHubLinkChecker(
        HttpClient httpClient,
        IOptions<ExternalApiSettings> settings,
        ILogger<GitHubLinkChecker> logger)
    {
        _httpClient = httpClient;
        _githubSettings = settings.Value.GitHub;
        _logger = logger;

        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("LinkTracker-Scrapper/1.0");
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        _httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var token = _githubSettings.Token;
        if (!string.IsNullOrWhiteSpace(token))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }
    }

    public bool CanHandle(Uri url)
    {
        return url.Scheme is "http" or "https"
               && string.Equals(url.Host, "github.com", StringComparison.OrdinalIgnoreCase)
               && TryParseOwnerRepo(url, out _, out _);
    }

    public async Task<Result<IReadOnlyList<LinkUpdateInfo>, Failure>> GetUpdatesAsync(
        Uri url, DateTime since, CancellationToken ct = default)
    {
        if (!TryParseOwnerRepo(url, out var owner, out var repo))
        {
            return Result.Failure<IReadOnlyList<LinkUpdateInfo>, Failure>(
                Error.Validation(null, $"Не удалось распарсить owner/repo из URL: {url}"));
        }

        try
        {
            var query = $"/repos/{owner}/{repo}/issues?state=all&sort=created&direction=desc&per_page={_githubSettings.RecentUpdatesLimit}";
            if (since > DateTime.MinValue)
            {
                query += $"&since={since:O}";
            }

            var response = await _httpClient.GetAsync(query, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GitHub API вернул {StatusCode} для {Url}", (int)response.StatusCode, url);
                return Result.Failure<IReadOnlyList<LinkUpdateInfo>, Failure>(
                    Error.Failure(null, $"GitHub API вернул {(int)response.StatusCode} для {url}"));
            }

            var issues = await response.Content.ReadFromJsonAsync<List<GitHubIssueResponse>>(ct)
                ?? [];

            var updates = issues
                .Where(i => i.CreatedAt > since)
                .Select(i => new LinkUpdateInfo(
                    i.Title,
                    i.User.Login,
                    i.CreatedAt,
                    StringHelpers.TruncatePreview(i.Body),
                    i.PullRequest is not null ? LinkUpdateType.NewPullRequest : LinkUpdateType.NewIssue))
                .ToList();

            _logger.LogInformation("GitHub {Owner}/{Repo}: найдено {Count} обновлений с {Since}",
                owner, repo, updates.Count, since);

            return updates;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при запросе к GitHub API для {Url}", url);
            return Result.Failure<IReadOnlyList<LinkUpdateInfo>, Failure>(
                Error.Failure(null, $"Ошибка при запросе к GitHub API: {ex.Message}"));
        }
    }

    private static readonly HashSet<string> ReservedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "settings", "features", "explore", "topics", "trending", "collections",
        "events", "sponsors", "issues", "pulls", "codespaces", "marketplace",
        "notifications", "new", "organizations", "login", "signup", "about",
    };

    private static bool TryParseOwnerRepo(Uri url, out string owner, out string repo)
    {
        owner = string.Empty;
        repo = string.Empty;

        var segments = url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length < 2)
        {
            return false;
        }

        if (ReservedPaths.Contains(segments[0]))
        {
            return false;
        }

        owner = segments[0];
        repo = segments[1];
        return true;
    }
}
