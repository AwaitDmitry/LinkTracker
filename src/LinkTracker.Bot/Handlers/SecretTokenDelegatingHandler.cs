using LinkTracker.Bot.Configuration;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Handlers;

public class SecretTokenDelegatingHandler : DelegatingHandler
{
    private const string SecretTokenHeader = "X-Secret-Token";

    private readonly string _secretToken;

    public SecretTokenDelegatingHandler(IOptions<ScrapperClientOptions> options)
    {
        _secretToken = options.Value.SecretToken;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(_secretToken))
        {
            request.Headers.TryAddWithoutValidation(SecretTokenHeader, _secretToken);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
