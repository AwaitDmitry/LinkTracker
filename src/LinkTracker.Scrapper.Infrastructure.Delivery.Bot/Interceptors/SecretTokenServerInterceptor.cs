using Grpc.Core;
using Grpc.Core.Interceptors;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Interceptors;

public class SecretTokenServerInterceptor : Interceptor
{
    private const string SecretTokenMetadataKey = "x-secret-token";

    private readonly string _expectedToken;

    public SecretTokenServerInterceptor(IOptions<BotClientOptions> options)
    {
        _expectedToken = options.Value.SecretToken;
    }

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        if (!string.IsNullOrEmpty(_expectedToken))
        {
            var token = context.RequestHeaders.GetValue(SecretTokenMetadataKey);

            if (!string.Equals(token, _expectedToken, StringComparison.Ordinal))
            {
                throw new RpcException(new Status(StatusCode.Unauthenticated, "Невалидный или пустой secret token"));
            }
        }

        return await continuation(request, context);
    }
}
