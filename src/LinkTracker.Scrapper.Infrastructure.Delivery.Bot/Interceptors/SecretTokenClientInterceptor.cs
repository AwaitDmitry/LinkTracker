using Grpc.Core;
using Grpc.Core.Interceptors;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Interceptors;

public class SecretTokenClientInterceptor : Interceptor
{
    private const string SecretTokenMetadataKey = "x-secret-token";

    private readonly string _secretToken;

    public SecretTokenClientInterceptor(IOptions<BotClientOptions> options)
    {
        _secretToken = options.Value.SecretToken;
    }

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        if (!string.IsNullOrEmpty(_secretToken))
        {
            var metadata = context.Options.Headers ?? new Metadata();
            metadata.Add(SecretTokenMetadataKey, _secretToken);

            var newOptions = context.Options.WithHeaders(metadata);
            context = new ClientInterceptorContext<TRequest, TResponse>(
                context.Method, context.Host, newOptions);
        }

        return continuation(request, context);
    }
}
