using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Middleware;

public class SecretTokenAuthenticationMiddlewareTests
{
    private static SecretTokenAuthenticationMiddleware CreateMiddleware(
        string secretToken,
        RequestDelegate? next = null)
    {
        var options = Options.Create(new ScrapperClientOptions { SecretToken = secretToken });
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
    public async Task InvokeAsync_UpdatesPath_NoToken_Returns401()
    {
        var middleware = CreateMiddleware("valid-token");
        var context = CreateContext("/updates");

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_UpdatesPath_WrongToken_Returns401()
    {
        var middleware = CreateMiddleware("valid-token");
        var context = CreateContext("/updates", "wrong-token");

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_UpdatesPath_CorrectToken_CallsNext()
    {
        var nextCalled = false;
        var middleware = CreateMiddleware("valid-token", _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("/updates", "valid-token");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
        Assert.NotEqual(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_NonUpdatesPath_NoToken_NoCallsNext()
    {
        var nextCalled = false;
        var middleware = CreateMiddleware("valid-token", _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateContext("/updates");

        await middleware.InvokeAsync(context);

        Assert.False(nextCalled);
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
        var context = CreateContext("/updates");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }
}
