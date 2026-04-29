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
public class StackOverflowIntegrationTests : IClassFixture<WireMockFixture>
{
    private readonly WireMockFixture _fixture;

    private static readonly IOptions<ExternalApiSettings> DefaultSettings =
        Options.Create(new ExternalApiSettings());

    private static readonly DateTime Since = new(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    public StackOverflowIntegrationTests(WireMockFixture fixture)
    {
        _fixture = fixture;
        _fixture.Server.Reset();
    }

    private StackOverflowLinkChecker CreateChecker(IOptions<ExternalApiSettings>? settings = null)
    {
        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(_fixture.BaseUrl),
        };
        return new StackOverflowLinkChecker(httpClient, settings ?? DefaultSettings,
            NullLogger<StackOverflowLinkChecker>.Instance);
    }

    [Fact]
    public async Task GetUpdatesAsync_NewAnswer_ReturnsCorrectInfo()
    {
        SetupQuestionStub(12345, "How to parse stackoveflow?");

        var answersResponse = new
        {
            items = new[]
            {
                new
                {
                    answer_id = 1,
                    owner = new { display_name = "guru" },
                    body = "<p>use brain</p>",
                    creation_date = 1749600000, // 2025-06-11
                },
            },
        };

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/answers")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(answersResponse)));

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/comments")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new { items = Array.Empty<object>() })));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345/how-to-parse-stackoverflow"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);

        var answer = result.Value[0];
        Assert.Equal("How to parse stackoveflow?", answer.Title);
        Assert.Equal("guru", answer.Author);
        Assert.Equal(LinkUpdateType.NewAnswer, answer.Type);
        Assert.Contains("use brain", answer.Preview);
    }

    [Fact]
    public async Task GetUpdatesAsync_NewComment_ReturnsCorrectInfo()
    {
        SetupQuestionStub(12345, "How to parse stackoveflow?");

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/answers")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new { items = Array.Empty<object>() })));

        var commentsResponse = new
        {
            items = new[]
            {
                new
                {
                    comment_id = 1,
                    owner = new { display_name = "reviewer" },
                    body = "Have you tried api requests?",
                    creation_date = 1749600000,
                },
            },
        };

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/comments")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(commentsResponse)));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345/how-to-parse-stackoverflow"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);

        var comment = result.Value[0];
        Assert.Equal("reviewer", comment.Author);
        Assert.Equal(LinkUpdateType.NewComment, comment.Type);
        Assert.Contains("Have you tried api requests?", comment.Preview);
    }

    [Fact]
    public async Task GetUpdatesAsync_ServerError_ReturnsFailure()
    {
        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(503));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345/test"), Since);

        Assert.True(result.IsFailure);
        Assert.Contains("503", result.Error.First().Message);
    }

    [Fact]
    public async Task GetUpdatesAsync_NoUpdates_ReturnsEmptyList()
    {
        SetupQuestionStub(12345, "Question");

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/answers")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new { items = Array.Empty<object>() })));

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/comments")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new { items = Array.Empty<object>() })));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345/test"), Since);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task GetUpdatesAsync_LongBody_PreviewTruncatedTo200()
    {
        SetupQuestionStub(12345, "Question");

        var longBody = new string('x', 300);
        var answersResponse = new
        {
            items = new[]
            {
                new
                {
                    answer_id = 1,
                    owner = new { display_name = "user" },
                    body = longBody,
                    creation_date = 1749600000,
                },
            },
        };

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/answers")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(answersResponse)));

        _fixture.Server
            .Given(Request.Create()
                .WithPath("/2.3/questions/12345/comments")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new { items = Array.Empty<object>() })));

        var checker = CreateChecker();
        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345/test"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(203, result.Value[0].Preview.Length);
    }


    private void SetupQuestionStub(long questionId, string title)
    {
        var questionResponse = new
        {
            items = new[] { new { question_id = questionId, title } },
        };

        _fixture.Server
            .Given(Request.Create()
                .WithPath($"/2.3/questions/{questionId}")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(questionResponse)));
    }
}
