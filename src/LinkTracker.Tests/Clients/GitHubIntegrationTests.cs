using System.Text.Json;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Infrastructure.ExternalSources;
using LinkTracker.Scrapper.Infrastructure.ExternalSources.Configuration;
using LinkTracker.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace LinkTracker.Tests.Clients;

[Trait("Category", "Integration")]
public class GitHubIntegrationTests : IClassFixture<WireMockFixture>
{
    private readonly WireMockFixture _fixture;

    private static readonly IOptions<ExternalApiSettings> DefaultSettings =
        Options.Create(new ExternalApiSettings());

    private static readonly DateTime Since = new(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    public GitHubIntegrationTests(WireMockFixture fixture)
    {
        _fixture = fixture;
        _fixture.Server.Reset();
    }

    private GitHubLinkChecker CreateChecker(IOptions<ExternalApiSettings>? settings = null)
    {
        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(_fixture.BaseUrl),
        };
        return new GitHubLinkChecker(httpClient, settings ?? DefaultSettings,
            NullLogger<GitHubLinkChecker>.Instance);
    }

    [Fact]
    public async Task GetUpdatesAsync_IssueAndPR_ReturnsCorrectTypes()
    {
        var issues = new[]
        {
            new
            {
                number = 1,
                title = "Bug fix",
                user = new { login = "dev1" },
                body = "Fixed the bug in parser",
                created_at = "2025-06-10T10:00:00Z",
                pull_request = (object?)null,
            },
            new
            {
                number = 2,
                title = "Add feature",
                user = new { login = "dev2" },
                body = "New feature implementation",
                created_at = "2025-06-11T12:00:00Z",
                pull_request = (object?)new { url = "https://api.github.com/repos/owner/repo/pulls/2" },
            },
        };

        _fixture.Server
            .Given(Request.Create().WithPath("/repos/owner/repo/issues").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(issues)));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://github.com/owner/repo"), Since);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);

        var issue = result.Value.First(u => u.Type == LinkUpdateType.NewIssue);
        Assert.Equal("Bug fix", issue.Title);
        Assert.Equal("dev1", issue.Author);
        Assert.Contains("Fixed the bug", issue.Preview);

        var pr = result.Value.First(u => u.Type == LinkUpdateType.NewPullRequest);
        Assert.Equal("Add feature", pr.Title);
        Assert.Equal("dev2", pr.Author);
    }

    [Fact]
    public async Task GetUpdatesAsync_ServerError_ReturnsFailure()
    {
        _fixture.Server
            .Given(Request.Create().WithPath("/repos/owner/repo/issues").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(503));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://github.com/owner/repo"), Since);

        Assert.True(result.IsFailure);
        Assert.Contains("503", result.Error.First().Message);
    }

    [Fact]
    public async Task GetUpdatesAsync_EmptyResponse_ReturnsEmptyList()
    {
        _fixture.Server
            .Given(Request.Create().WithPath("/repos/owner/repo/issues").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("[]"));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://github.com/owner/repo"), Since);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task GetUpdatesAsync_LongBody_PreviewTruncatedTo200()
    {
        var longBody = new string('x', 300);
        var issues = new[]
        {
            new
            {
                number = 1,
                title = "Issue",
                user = new { login = "dev" },
                body = longBody,
                created_at = "2025-06-10T10:00:00Z",
                pull_request = (object?)null,
            },
        };

        _fixture.Server
            .Given(Request.Create().WithPath("/repos/owner/repo/issues").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(issues)));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://github.com/owner/repo"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(203, result.Value[0].Preview.Length);
    }

    [Fact]
    public async Task GetUpdatesAsync_FiltersOldIssues()
    {
        var issues = new[]
        {
            new
            {
                number = 1,
                title = "Old Issue",
                user = new { login = "dev" },
                body = "old",
                created_at = "2025-05-01T10:00:00Z",
                pull_request = (object?)null,
            },
            new
            {
                number = 2,
                title = "New Issue",
                user = new { login = "dev" },
                body = "new",
                created_at = "2025-06-10T10:00:00Z",
                pull_request = (object?)null,
            },
        };

        _fixture.Server
            .Given(Request.Create().WithPath("/repos/owner/repo/issues").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(issues)));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://github.com/owner/repo"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("New Issue", result.Value[0].Title);
    }
}
