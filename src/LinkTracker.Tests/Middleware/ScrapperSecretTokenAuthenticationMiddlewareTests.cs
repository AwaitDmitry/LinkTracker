using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using LinkTracker.Scrapper.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Middleware;

public class ScrapperSecretTokenAuthenticationMiddlewareTests
{
    private static SecretTokenAuthenticationMiddleware CreateMiddleware(
        string secretToken,
        RequestDelegate? next = null)
    {
        var options = Options.Create(new BotClientOptions { SecretToken = secretToken });
        next ??= _ => Task.CompletedTask;
        return new SecretTokenAuthenticationMiddleware(next, options);
    }

    private static DefaultHttpContext CreateContext(string path, string? tokenHeader = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        if (tokenHeader is not null)
        {
            context.Request.Headers["X-Secret-Token"] = tokenHeader;
        }

        return context;
    }

    [Fact]
    public async Task InvokeAsync_NoToken_Returns401()
    {
        var middleware = CreateMiddleware("valid-token");
        var context = CreateContext("/tg-chat/42");

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WrongToken_Returns401()
    {
        var middleware = CreateMiddleware("valid-token");
        var context = CreateContext("/links", "wrong-token");

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_CorrectToken_CallsNext()
    {
        var nextCalled = false;
        var middleware = CreateMiddleware("valid-token", _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("/links", "valid-token");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
        Assert.NotEqual(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_EmptySecretToken_SkipsValidation()
    {
        var nextCalled = false;
        var middleware = CreateMiddleware("", _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("/tg-chat/42");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_AnyPath_ValidatesToken()
    {
        var middleware = CreateMiddleware("secret");
        var context1 = CreateContext("/tg-chat/1");
        var context2 = CreateContext("/links");

        await middleware.InvokeAsync(context1);
        await middleware.InvokeAsync(context2);

        Assert.Equal(StatusCodes.Status401Unauthorized, context1.Response.StatusCode);
        Assert.Equal(StatusCodes.Status401Unauthorized, context2.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_NoToken_DoesNotCallNext()
    {
        var nextCalled = false;
        var middleware = CreateMiddleware("valid-token", _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("/links");

        await middleware.InvokeAsync(context);

        Assert.False(nextCalled);
    }
}
