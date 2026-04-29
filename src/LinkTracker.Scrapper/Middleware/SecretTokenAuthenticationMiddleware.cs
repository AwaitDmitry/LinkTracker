using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Middleware;

public class SecretTokenAuthenticationMiddleware
{
    private const string SecretTokenHeader = "X-Secret-Token";

    private readonly RequestDelegate _next;
    private readonly string _expectedToken;

    public SecretTokenAuthenticationMiddleware(
        RequestDelegate next,
        IOptions<BotClientOptions> options)
    {
        _next = next;
        _expectedToken = options.Value.SecretToken;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (string.IsNullOrEmpty(_expectedToken))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(SecretTokenHeader, out var tokenValue)
            || !string.Equals(tokenValue, _expectedToken, StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await _next(context);
    }
}
