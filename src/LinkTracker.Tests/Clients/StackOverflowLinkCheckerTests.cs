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

public class StackOverflowLinkCheckerTests
{
    private static readonly IOptions<ExternalApiSettings> DefaultSettings =
        Options.Create(new ExternalApiSettings());

    private static readonly DateTime Since = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static StackOverflowLinkChecker CreateChecker(
        HttpMessageHandler handler,
        IOptions<ExternalApiSettings>? settings = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.stackexchange.com"),
        };
        return new StackOverflowLinkChecker(httpClient, settings ?? DefaultSettings, NullLogger<StackOverflowLinkChecker>.Instance);
    }


    [Theory]
    [InlineData("https://stackoverflow.com/questions/12345", true)]
    [InlineData("https://stackoverflow.com/questions/12345/some-title", true)]
    [InlineData("https://www.stackoverflow.com/questions/99", true)]
    [InlineData("https://github.com/user/repo", false)]
    [InlineData("https://example.com", false)]
    [InlineData("https://stackoverflowjobs.com/jobs", false)]
    [InlineData("https://stackoverflow.com/users/12345/username", false)]
    [InlineData("https://stackoverflow.com/tags", false)]
    [InlineData("https://stackoverflow.com/help/asking", false)]
    [InlineData("tbank://stackoverflow.com/questions/12345", false)]
    public void CanHandle_ReturnsExpectedResult(string url, bool expected)
    {
        var checker = CreateChecker(new FakeHandler(HttpStatusCode.OK));

        var result = checker.CanHandle(new Uri(url));

        Assert.Equal(expected, result);
    }


    [Fact]
    public async Task GetUpdatesAsync_NewAnswer_ReturnsLinkUpdateInfo()
    {
        var creationDate = new DateTimeOffset(2025, 6, 15, 10, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        var handler = CreateHandlerWithResponses(
            question: new StackOverflowQuestionResponse([new StackOverflowQuestion(12345, "Test question", 0)]),
            answers: new StackOverflowAnswerResponse([
                new StackOverflowAnswer(1, new StackOverflowOwner("answerer"), "Answer body text", creationDate),
            ]),
            comments: new StackOverflowCommentResponse([]));
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345/some-title"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Test question", result.Value[0].Title);
        Assert.Equal("answerer", result.Value[0].Author);
        Assert.Equal("Answer body text", result.Value[0].Preview);
        Assert.Equal(LinkUpdateType.NewAnswer, result.Value[0].Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_NewComment_ReturnsLinkUpdateInfo()
    {
        var creationDate = new DateTimeOffset(2025, 6, 15, 10, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        var handler = CreateHandlerWithResponses(
            question: new StackOverflowQuestionResponse([new StackOverflowQuestion(12345, "Test question", 0)]),
            answers: new StackOverflowAnswerResponse([]),
            comments: new StackOverflowCommentResponse([
                new StackOverflowComment(1, new StackOverflowOwner("commenter"), "Comment text", creationDate),
            ]));
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345"), Since);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Test question", result.Value[0].Title);
        Assert.Equal("commenter", result.Value[0].Author);
        Assert.Equal("Comment text", result.Value[0].Preview);
        Assert.Equal(LinkUpdateType.NewComment, result.Value[0].Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_NoUpdates_ReturnsEmptyList()
    {
        var handler = CreateHandlerWithResponses(
            question: new StackOverflowQuestionResponse([new StackOverflowQuestion(12345, "Q", 0)]),
            answers: new StackOverflowAnswerResponse([]),
            comments: new StackOverflowCommentResponse([]));
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345"), Since);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task GetUpdatesAsync_InvalidUrl_ReturnsValidationError()
    {
        var handler = new FakeHandler(HttpStatusCode.OK);
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/users/12345"), Since);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.First().Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_ApiReturns500_ReturnsFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.InternalServerError);
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345"), Since);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Failure, result.Error.First().Type);
    }

    [Fact]
    public async Task GetUpdatesAsync_ApiReturns404_ReturnsFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.NotFound);
        var checker = CreateChecker(handler);

        var result = await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345"), Since);

        Assert.True(result.IsFailure);
    }


    [Fact]
    public async Task GetUpdatesAsync_SendsRequiredHeaders()
    {
        var handler = CreateHandlerWithResponses(
            question: new StackOverflowQuestionResponse([new StackOverflowQuestion(12345, "Q", 0)]),
            answers: new StackOverflowAnswerResponse([]),
            comments: new StackOverflowCommentResponse([]));
        var checker = CreateChecker(handler);

        await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345"), Since);

        var request = handler.Requests[0];
        Assert.Contains("LinkTracker-Scrapper/1.0", request.Headers.UserAgent.ToString());
        Assert.Contains("application/json", request.Headers.Accept.ToString());
    }

    [Fact]
    public async Task GetUpdatesAsync_WithKey_SendsAuthorizationHeader()
    {
        var settings = Options.Create(new ExternalApiSettings
        {
            StackExchange = new StackExchangeSettings { Key = "se_key_abc" }
        });
        var handler = CreateHandlerWithResponses(
            question: new StackOverflowQuestionResponse([new StackOverflowQuestion(12345, "Q", 0)]),
            answers: new StackOverflowAnswerResponse([]),
            comments: new StackOverflowCommentResponse([]));
        var checker = CreateChecker(handler, settings);

        await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345"), Since);

        var auth = handler.Requests[0].Headers.Authorization;
        Assert.NotNull(auth);
        Assert.Equal("Bearer", auth.Scheme);
        Assert.Equal("se_key_abc", auth.Parameter);
    }

    [Fact]
    public async Task GetUpdatesAsync_WithoutKey_NoAuthorizationHeader()
    {
        var handler = CreateHandlerWithResponses(
            question: new StackOverflowQuestionResponse([new StackOverflowQuestion(12345, "Q", 0)]),
            answers: new StackOverflowAnswerResponse([]),
            comments: new StackOverflowCommentResponse([]));
        var checker = CreateChecker(handler);

        await checker.GetUpdatesAsync(
            new Uri("https://stackoverflow.com/questions/12345"), Since);

        Assert.Null(handler.Requests[0].Headers.Authorization);
    }

    private static FakeHandler CreateHandlerWithResponses(
        StackOverflowQuestionResponse question,
        StackOverflowAnswerResponse answers,
        StackOverflowCommentResponse comments)
    {
        return new FakeHandler(new Dictionary<string, (HttpStatusCode, HttpContent?)>
        {
            ["questions/12345?"] = (HttpStatusCode.OK, JsonContent.Create(question)),
            ["answers?"] = (HttpStatusCode.OK, JsonContent.Create(answers)),
            ["comments?"] = (HttpStatusCode.OK, JsonContent.Create(comments)),
        });
    }

    private class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _defaultStatusCode;
        private readonly Dictionary<string, (HttpStatusCode StatusCode, HttpContent? Content)>? _responses;

        public List<HttpRequestMessage> Requests { get; } = [];

        public FakeHandler(HttpStatusCode defaultStatusCode)
        {
            _defaultStatusCode = defaultStatusCode;
        }

        public FakeHandler(Dictionary<string, (HttpStatusCode, HttpContent?)> responses)
        {
            _defaultStatusCode = HttpStatusCode.OK;
            _responses = responses;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);

            if (_responses is not null)
            {
                var uri = request.RequestUri!.PathAndQuery;
                foreach (var (key, (statusCode, content)) in _responses)
                {
                    if (uri.Contains(key))
                    {
                        return Task.FromResult(new HttpResponseMessage(statusCode) { Content = content });
                    }
                }
            }

            return Task.FromResult(new HttpResponseMessage(_defaultStatusCode));
        }
    }
}
