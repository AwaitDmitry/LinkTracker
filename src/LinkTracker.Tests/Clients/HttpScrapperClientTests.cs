using System.Net;
using System.Net.Http.Json;
using LinkTracker.Bot.Clients;
using LinkTracker.Shared.Contracts;
using Microsoft.Extensions.Logging.Abstractions;

namespace LinkTracker.Tests.Clients;

public class HttpScrapperClientTests
{
    private static HttpScrapperClient CreateClient(HttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:5001"),
        };
        return new HttpScrapperClient(httpClient, NullLogger<HttpScrapperClient>.Instance);
    }

    [Fact]
    public async Task RegisterChatAsync_Success_ReturnsSuccess()
    {
        var handler = new FakeHandler(HttpStatusCode.OK);
        var client = CreateClient(handler);

        var result = await client.RegisterChatAsync(42);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("/tg-chat/42", handler.LastRequest.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task RegisterChatAsync_Conflict_ReturnsFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.Conflict);
        var client = CreateClient(handler);

        var result = await client.RegisterChatAsync(42);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task DeleteChatAsync_Success_ReturnsSuccess()
    {
        var handler = new FakeHandler(HttpStatusCode.OK);
        var client = CreateClient(handler);

        var result = await client.DeleteChatAsync(99);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
        Assert.Equal("/tg-chat/99", handler.LastRequest.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task DeleteChatAsync_NotFound_ReturnsFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.NotFound);
        var client = CreateClient(handler);

        var result = await client.DeleteChatAsync(99);

        Assert.True(result.IsFailure);
        var error = result.Error.First();
        Assert.Equal(Shared.Errors.ErrorType.NotFound, error.Type);
    }

    [Fact]
    public async Task GetLinksAsync_Success_DeserializesResponse()
    {
        var responseBody = new ListLinksResponse(
            [
                new LinkResponse(1, new Uri("https://github.com/test"), ["tag1"]),
            ],
            1
        );
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(responseBody));
        var client = CreateClient(handler);

        var result = await client.GetLinksAsync(42);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Links);
        Assert.Equal("https://github.com/test", result.Value.Links[0].Url.ToString());
        Assert.Equal("tag1", result.Value.Links[0].Tags[0]);

        Assert.True(handler.LastRequest!.Headers.TryGetValues("Tg-Chat-Id", out var values));
        Assert.Equal("42", values!.First());
    }

    [Fact]
    public async Task AddLinkAsync_Success_DeserializesResponse()
    {
        var linkResponse = new LinkResponse(1, new Uri("https://github.com/new"), ["work"]);
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(linkResponse));
        var client = CreateClient(handler);

        var request = new AddLinkRequest(new Uri("https://github.com/new"), ["work"]);
        var result = await client.AddLinkAsync(42, request);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://github.com/new", result.Value.Url.ToString());
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("/links", handler.LastRequest.RequestUri!.AbsolutePath);
        Assert.True(handler.LastRequest.Headers.TryGetValues("Tg-Chat-Id", out var values));
        Assert.Equal("42", values!.First());
    }

    [Fact]
    public async Task AddLinkAsync_Conflict_ReturnsConflictFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.Conflict);
        var client = CreateClient(handler);

        var request = new AddLinkRequest(new Uri("https://github.com/dup"), []);
        var result = await client.AddLinkAsync(42, request);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task RemoveLinkAsync_Success_DeserializesResponse()
    {
        var linkResponse = new LinkResponse(1, new Uri("https://github.com/del"), []);
        var handler = new FakeHandler(HttpStatusCode.OK, JsonContent.Create(linkResponse));
        var client = CreateClient(handler);

        var request = new RemoveLinkRequest(new Uri("https://github.com/del"));
        var result = await client.RemoveLinkAsync(42, request);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://github.com/del", result.Value.Url.ToString());
        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
    }

    [Fact]
    public async Task RemoveLinkAsync_NotFound_ReturnsNotFoundFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.NotFound);
        var client = CreateClient(handler);

        var request = new RemoveLinkRequest(new Uri("https://github.com/missing"));
        var result = await client.RemoveLinkAsync(42, request);

        Assert.True(result.IsFailure);
        var error = result.Error.First();
        Assert.Equal(Shared.Errors.ErrorType.NotFound, error.Type);
    }

    [Fact]
    public async Task RegisterChatAsync_ServerError_ReturnsFailureErrorType()
    {
        var handler = new FakeHandler(HttpStatusCode.InternalServerError);
        var client = CreateClient(handler);

        var result = await client.RegisterChatAsync(42);

        Assert.True(result.IsFailure);
        var error = result.Error.First();
        Assert.Equal(Shared.Errors.ErrorType.Failure, error.Type);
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
