using System.Net;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Application.ClientResponses;
using LinkTracker.Scrapper.Domain.Enums;
using LinkTracker.Scrapper.Infrastructure.ExternalSources;
using LinkTracker.Scrapper.Infrastructure.ExternalSources.Configuration;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Clients;

public class GitHubLinkCheckerTests
{
    private static readonly IOptions<ExternalApiSettings> DefaultSettings =
        Options.Create(new ExternalApiSettings());

    private static readonly DateTime Since = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static GitHubLinkChecker CreateChecker(
        HttpMessageHandler handler,
        IOptions<ExternalApiSettings>? settings = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.github.com"),
        };
        return new GitHubLinkChecker(httpClient, settings ?? DefaultSettings, NullLogger<GitHubLinkChecker>.Instance);
    }


    [Theory]
    [InlineData("https://github.com/user/repo", true)]
    [InlineData("https://github.com/dotnet/runtime", true)]
    [InlineData("https://GITHUB.COM/user/repo", true)]
    [InlineData("https://stackoverflow.com/questions/123", false)]
    [InlineData("https://gitlab.com/user/repo", false)]
    [InlineData("https://example.com", false)]
    [InlineData("https://github.com/settings/profile", false)]
    [InlineData("https://github.com/features/actions", false)]
    [InlineData("tbank://github.com/user/repo", false)]
    public void CanHandle_ReturnsExpectedResult(string url, bool expected)
    {
        var checker = CreateChecker(new FakeHandler(HttpStatusCode.OK));

        var result = checker.CanHandle(new Uri(url));

        Assert.Equal(expected, result);
    }


    [Fact]
    public async Task GetUpdatesAsync_NewIssue_ReturnsLinkUpdateInfo()
    {
        var createdAt = new DateTime(2025, 6, 15, 10, 30, 0, DateTimeKind.Utc);
        var issues = new List<GitHubIssueResponse>
        {
            new(1, "Bug report", new GitHubUser("testuser"), "text", createdAt, null),
        };
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(issues));
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Bug report", result.Value[0].Title);
        Assert.Equal("testuser", result.Value[0].Author);
        Assert.Equal("text", result.Value[0].Preview);
        Assert.Equal(LinkUpdateType.NewIssue, result.Value[0].Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_NewPR_ReturnsNewPullRequestType()
    {
        var createdAt = new DateTime(2025, 6, 15, 10, 30, 0, DateTimeKind.Utc);
        var issues = new List<GitHubIssueResponse>
        {
            new(2, "Fix typo", new GitHubUser("dev"), "PR body", createdAt, new object()),
        };
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(issues));
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(LinkUpdateType.NewPullRequest, result.Value[0].Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_SendsCorrectApiPath()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(new List<GitHubIssueResponse>()));
        var checker = CreateChecker(handler);

        await checker.GetUpdatesAsync(new Uri("https://github.com/dotnet/runtime"), Since);

        Assert.StartsWith("/repos/dotnet/runtime/issues", handler.LastRequest!.RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Get, handler.LastRequest.Method);
    }

    [Fact]
    public async Task GetUpdatesAsync_UrlWithExtraSegments_ParsesOwnerRepo()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(new List<GitHubIssueResponse>()));
        var checker = CreateChecker(handler);

        await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo/tree/main/src"), Since);

        Assert.StartsWith("/repos/user/repo/issues", handler.LastRequest!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task GetUpdatesAsync_InvalidUrl_ReturnsValidationError()
    {
        var handler = new FakeHandler(HttpStatusCode.OK);
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(new Uri("https://github.com/"), Since);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.First().Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_ApiReturns404_ReturnsFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.NotFound);
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(new Uri("https://github.com/user/nonexistent"), Since);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Failure, result.Error.First().Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_ApiReturns500_ReturnsFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.InternalServerError);
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo"), Since);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task GetUpdatesAsync_FiltersOutOldIssues()
    {
        var since = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var issues = new List<GitHubIssueResponse>
        {
            new(1, "Old issue", new GitHubUser("user1"), "body", new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Utc), null),
            new(2, "New issue", new GitHubUser("user2"), "body", new DateTime(2025, 7, 1, 0, 0, 0, DateTimeKind.Utc), null),
        };
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(issues));
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo"), since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("New issue", result.Value[0].Title);
    }


    [Fact]
    public async Task GetUpdatesAsync_SendsRequiredHeaders()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(new List<GitHubIssueResponse>()));
        var checker = CreateChecker(handler);

        await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo"), Since);

        var request = handler.LastRequest!;
        Assert.Contains("LinkTracker-Scrapper/1.0", request.Headers.UserAgent.ToString());
        Assert.Contains("application/vnd.github+json", request.Headers.Accept.ToString());
        Assert.True(request.Headers.Contains("X-GitHub-Api-Version"));
        Assert.Equal("2022-11-28", request.Headers.GetValues("X-GitHub-Api-Version").First());
    }

    [Fact]
    public async Task GetUpdatesAsync_WithToken_SendsAuthorizationHeader()
    {
        var settings = Options.Create(new ExternalApiSettings
        {
            GitHub = new GitHubSettings { Token = "ghp_test_token_123" }
        });
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(new List<GitHubIssueResponse>()));
        var checker = CreateChecker(handler, settings);

        await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo"), Since);

        var auth = handler.LastRequest!.Headers.Authorization;
        Assert.NotNull(auth);
        Assert.Equal("Bearer", auth.Scheme);
        Assert.Equal("ghp_test_token_123", auth.Parameter);
    }

    [Fact]
    public async Task GetUpdatesAsync_WithoutToken_NoAuthorizationHeader()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(new List<GitHubIssueResponse>()));
        var checker = CreateChecker(handler);

        await checker.GetUpdatesAsync(new Uri("https://github.com/user/repo"), Since);

        Assert.Null(handler.LastRequest!.Headers.Authorization);
    }

    private class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly HttpContent? _content;

        public HttpRequestMessage? LastRequest { get; private set; }

        public FakeHandler(HttpStatusCode statusCode, HttpContent? content = null)
        {
            _statusCode = statusCode;
            _content = content;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;

            var response = new HttpResponseMessage(_statusCode);
            if (_content is not null)
            {
                response.Content = _content;
            }

            return Task.FromResult(response);
        }
    }
}
