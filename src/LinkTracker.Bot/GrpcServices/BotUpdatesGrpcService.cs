using System.Text.Json;
using Grpc.Core;
using LinkTracker.Bot.Services;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using LinkTracker.Shared.Protos.Bot;

namespace LinkTracker.Bot.GrpcServices;

public class BotUpdatesGrpcService : BotUpdatesService.BotUpdatesServiceBase
{
    private readonly IBotUpdateService _botUpdateService;
    private readonly ILogger<BotUpdatesGrpcService> _logger;

    public BotUpdatesGrpcService(IBotUpdateService botUpdateService, ILogger<BotUpdatesGrpcService> logger)
    {
        _botUpdateService = botUpdateService;
        _logger = logger;
    }

    public override async Task<Google.Protobuf.WellKnownTypes.Empty> SendUpdate(
        LinkUpdateMessage request,
        ServerCallContext context)
    {
        var update = new LinkUpdate(
            request.Id,
            new Uri(request.Url),
            request.Description,
            request.TgChatIds.ToList()
        );

        var result = await _botUpdateService.ProcessUpdateAsync(update, context.CancellationToken);

        if (result.IsFailure)
        {
            var errors = result.Error.ToArray();

            var distinctTypes = errors.Select(e => e.Type).Distinct().ToArray();

            var statusCode = distinctTypes.Length > 1
                ? StatusCode.Internal
                : distinctTypes[0] switch
                {
                    ErrorType.Validation => StatusCode.InvalidArgument,
                    ErrorType.NotFound => StatusCode.NotFound,
                    ErrorType.Conflict => StatusCode.AlreadyExists,
                    ErrorType.Forbidden => StatusCode.PermissionDenied,
                    ErrorType.Unauthorized => StatusCode.Unauthenticated,
                    _ => StatusCode.Internal,
                };

            _logger.LogWarning("Failed to process update request with errors: {Errors}",
                string.Join("; ", errors.Select(e => e.Message)));

            var detail = JsonSerializer.Serialize(errors);

            throw new RpcException(new Status(statusCode, detail));
        }

        _logger.LogInformation("Successfully processed update request");

        return new Google.Protobuf.WellKnownTypes.Empty();
    }
}
