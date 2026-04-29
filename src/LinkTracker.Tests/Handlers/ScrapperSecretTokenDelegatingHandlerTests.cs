using System.Net;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Handlers;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Handlers;

public class ScrapperSecretTokenDelegatingHandlerTests
{
    [Fact]
    public async Task SendAsync_WithToken_AddsHeaderToRequest()
    {
        var options = Options.Create(new BotClientOptions { SecretToken = "scrapper-secret" });
        var handler = new SecretTokenDelegatingHandler(options)
        {
            InnerHandler = new NoOpHandler(),
        };

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        await client.GetAsync("/updates");

        var lastRequest = ((NoOpHandler)handler.InnerHandler).LastRequest!;
        Assert.True(lastRequest.Headers.TryGetValues("X-Secret-Token", out var values));
        Assert.Equal("scrapper-secret", values!.Single());
    }

    [Fact]
    public async Task SendAsync_EmptyToken_DoesNotAddHeader()
    {
        var options = Options.Create(new BotClientOptions { SecretToken = "" });
        var handler = new SecretTokenDelegatingHandler(options)
        {
            InnerHandler = new NoOpHandler(),
        };

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        await client.GetAsync("/updates");

        var lastRequest = ((NoOpHandler)handler.InnerHandler).LastRequest!;
        Assert.False(lastRequest.Headers.Contains("X-Secret-Token"));
    }

    [Fact]
    public async Task SendAsync_WithToken_RequestStillSentSuccessfully()
    {
        var options = Options.Create(new BotClientOptions { SecretToken = "token" });
        var innerHandler = new NoOpHandler();
        var handler = new SecretTokenDelegatingHandler(options)
        {
            InnerHandler = innerHandler,
        };

        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        var response = await client.PostAsync("/updates", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(innerHandler.LastRequest);
        Assert.Equal("/updates", innerHandler.LastRequest.RequestUri!.AbsolutePath);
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
