using System.Net;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging.Abstractions;

namespace LinkTracker.Tests.Clients;

public class HttpBotClientTests
{
    private static HttpBotClient CreateClient(HttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:5205"),
        };
        return new HttpBotClient(httpClient, NullLogger<HttpBotClient>.Instance);
    }

    private static LinkUpdate CreateUpdate() =>
        new(1, new Uri("https://github.com/user/repo"), "Новый коммит", [42, 100]);


    [Fact]
    public async Task SendUpdateAsync_Success_ReturnsSuccess()
    {
        var handler = new FakeHandler(HttpStatusCode.OK);
        var client = CreateClient(handler);

        var result = await client.SendUpdateAsync(CreateUpdate());

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task SendUpdateAsync_Success_SendsPostToUpdates()
    {
        var handler = new FakeHandler(HttpStatusCode.OK);
        var client = CreateClient(handler);

        await client.SendUpdateAsync(CreateUpdate());

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("/updates", handler.LastRequest.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task SendUpdateAsync_Success_SendsJsonBody()
    {
        var handler = new FakeHandler(HttpStatusCode.OK);
        var client = CreateClient(handler);
        var update = CreateUpdate();

        await client.SendUpdateAsync(update);

        Assert.NotNull(handler.LastRequest!.Content);
        var body = await handler.LastRequest.Content!.ReadFromJsonAsync<LinkUpdate>();
        Assert.NotNull(body);
        Assert.Equal(update.Url, body!.Url);
        Assert.Equal(update.Description, body.Description);
        Assert.Equal(update.TgChatIds, body.TgChatIds);
    }


    [Fact]
    public async Task SendUpdateAsync_NotFound_ReturnsNotFoundFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.NotFound);
        var client = CreateClient(handler);

        var result = await client.SendUpdateAsync(CreateUpdate());

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.First().Type);
    }

    [Fact]
    public async Task SendUpdateAsync_BadRequest_ReturnsValidationFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.BadRequest);
        var client = CreateClient(handler);

        var result = await client.SendUpdateAsync(CreateUpdate());

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.First().Type);
    }

    [Fact]
    public async Task SendUpdateAsync_ServerError_ReturnsFailureErrorType()
    {
        var handler = new FakeHandler(HttpStatusCode.InternalServerError);
        var client = CreateClient(handler);

        var result = await client.SendUpdateAsync(CreateUpdate());

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Failure, result.Error.First().Type);
    }

    [Fact]
    public async Task SendUpdateAsync_Forbidden_ReturnsForbiddenFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.Forbidden);
        var client = CreateClient(handler);

        var result = await client.SendUpdateAsync(CreateUpdate());

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.First().Type);
    }

    [Fact]
    public async Task SendUpdateAsync_Unauthorized_ReturnsUnauthorizedFailure()
    {
        var handler = new FakeHandler(HttpStatusCode.Unauthorized);
        var client = CreateClient(handler);

        var result = await client.SendUpdateAsync(CreateUpdate());

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.First().Type);
    }

    [Fact]
    public async Task SendUpdateAsync_WithErrorBody_ReadsErrorDetails()
    {
        var errors = new[] { Error.Failure("update.error", "Update failed").First() };
        var handler = new FakeHandler(HttpStatusCode.InternalServerError, JsonContent.Create(errors));
        var client = CreateClient(handler);

        var result = await client.SendUpdateAsync(CreateUpdate());

        Assert.True(result.IsFailure);
        var error = result.Error.First();
        Assert.Equal("update.error", error.Code);
        Assert.Equal("Update failed", error.Message);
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
