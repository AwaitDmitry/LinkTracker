using System.Text.Json;
using CSharpFunctionalExtensions;
using Grpc.Core;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using LinkTracker.Shared.Protos.Bot;
using Microsoft.Extensions.Logging;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;

public class GrpcBotClient : IBotClient
{
    private readonly BotUpdatesService.BotUpdatesServiceClient _grpcClient;
    private readonly ILogger<GrpcBotClient> _logger;

    public GrpcBotClient(
        BotUpdatesService.BotUpdatesServiceClient grpcClient,
        ILogger<GrpcBotClient> logger)
    {
        _grpcClient = grpcClient;
        _logger = logger;
    }

    public async Task<UnitResult<Failure>> SendUpdateAsync(LinkUpdate update, CancellationToken ct = default)
    {
        try
        {
            var message = new LinkUpdateMessage
            {
                Id = update.Id,
                Url = update.Url.ToString(),
                Description = update.Description,
            };
            message.TgChatIds.AddRange(update.TgChatIds);

            await _grpcClient.SendUpdateAsync(message, cancellationToken: ct);

            return UnitResult.Success<Failure>();
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "gRPC SendUpdate failed, status={StatusCode}", ex.StatusCode);
            return MapRpcException(ex);
        }
    }

    private Failure MapRpcException(RpcException ex)
    {
        try
        {
            var errors = JsonSerializer.Deserialize<Error[]>(ex.Status.Detail);
            if (errors is { Length: > 0 })
            {
                return new Failure(errors);
            }
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Не удалось десериализовать ошибки из gRPC Detail");
        }

        var fallbackMessage = ex.Status.Detail;

        return ex.StatusCode switch
        {
            StatusCode.NotFound => Error.NotFound(null, fallbackMessage),
            StatusCode.AlreadyExists => Error.Conflict(null, fallbackMessage),
            StatusCode.InvalidArgument => Error.Validation(null, fallbackMessage),
            StatusCode.PermissionDenied => Error.Forbidden(null, fallbackMessage),
            StatusCode.Unauthenticated => Error.Unauthorized(null, fallbackMessage),
            _ => Error.Failure(null, fallbackMessage),
        };
    }
}
