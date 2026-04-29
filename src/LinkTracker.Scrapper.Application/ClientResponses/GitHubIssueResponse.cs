using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.Application.ClientResponses;

public record GitHubIssueResponse(
    [property: JsonPropertyName("number")] int Number,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("user")] GitHubUser User,
    [property: JsonPropertyName("body")] string? Body,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt,
    [property: JsonPropertyName("pull_request")] object? PullRequest
);

public record GitHubUser(
    [property: JsonPropertyName("login")] string Login
);
