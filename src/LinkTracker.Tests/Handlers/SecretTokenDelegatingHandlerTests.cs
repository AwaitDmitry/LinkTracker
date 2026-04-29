using System.Net;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Handlers;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Handlers;

public class SecretTokenDelegatingHandlerTests
{
    [Fact]
    public async Task SendAsync_WithToken_AddsHeaderToRequest()
    {
        var options = Options.Create(new ScrapperClientOptions { SecretToken = "my-secret-123" });
        var handler = new SecretTokenDelegatingHandler(options)
        {
            InnerHandler = new NoOpHandler(),
        };

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        await client.GetAsync("/test");

        var lastRequest = ((NoOpHandler)handler.InnerHandler).LastRequest!;
        Assert.True(lastRequest.Headers.TryGetValues("X-Secret-Token", out var values));
        Assert.Equal("my-secret-123", values!.Single());
    }

    [Fact]
    public async Task SendAsync_EmptyToken_DoesNotAddHeader()
    {
        var options = Options.Create(new ScrapperClientOptions { SecretToken = "" });
        var handler = new SecretTokenDelegatingHandler(options)
        {
            InnerHandler = new NoOpHandler(),
        };

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        await client.GetAsync("/test");

        var lastRequest = ((NoOpHandler)handler.InnerHandler).LastRequest!;
        Assert.False(lastRequest.Headers.Contains("X-Secret-Token"));
    }

    [Fact]
    public async Task SendAsync_WithToken_RequestStillSentSuccessfully()
    {
        var options = Options.Create(new ScrapperClientOptions { SecretToken = "token" });
        var innerHandler = new NoOpHandler();
        var handler = new SecretTokenDelegatingHandler(options)
        {
            InnerHandler = innerHandler,
        };

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        var response = await client.GetAsync("/api/data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(innerHandler.LastRequest);
        Assert.Equal("/api/data", innerHandler.LastRequest.RequestUri!.AbsolutePath);
    }

    private class NoOpHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
