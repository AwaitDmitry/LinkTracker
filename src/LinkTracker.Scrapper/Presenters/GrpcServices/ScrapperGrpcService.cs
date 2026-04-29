using System.Text.Json;
using Grpc.Core;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using LinkTracker.Shared.Protos.Scrapper;

namespace LinkTracker.Scrapper.Presenters.GrpcServices;

public class ScrapperGrpcService : ScrapperService.ScrapperServiceBase
{
    private readonly ILinkService _linkService;
    private readonly ILogger<ScrapperGrpcService> _logger;

    public ScrapperGrpcService(ILinkService linkService, ILogger<ScrapperGrpcService> logger)
    {
        _linkService = linkService;
        _logger = logger;
    }

    public override async Task<Google.Protobuf.WellKnownTypes.Empty> RegisterChat(
        ChatIdRequest request,
        ServerCallContext context)
    {
        var result = await _linkService.RegisterChatAsync(request.Id, context.CancellationToken);

        if (result.IsFailure)
        {
            ThrowRpcException(result.Error);
        }

        _logger.LogInformation("Chat registered via gRPC: {ChatId}", request.Id);

        return new Google.Protobuf.WellKnownTypes.Empty();
    }

    public override async Task<Google.Protobuf.WellKnownTypes.Empty> DeleteChat(
        ChatIdRequest request,
        ServerCallContext context)
    {
        var result = await _linkService.DeleteChatAsync(request.Id, context.CancellationToken);

        if (result.IsFailure)
        {
            ThrowRpcException(result.Error);
        }

        _logger.LogInformation("Chat deleted via gRPC: {ChatId}", request.Id);

        return new Google.Protobuf.WellKnownTypes.Empty();
    }

    public override async Task<ListLinksReply> GetLinks(
        GetLinksRequest request,
        ServerCallContext context)
    {
        var result = await _linkService.GetLinksAsync(request.TgChatId, context.CancellationToken);

        if (result.IsFailure)
        {
            ThrowRpcException(result.Error);
        }

        var reply = new ListLinksReply { Size = result.Value.Size };

        foreach (var link in result.Value.Links)
        {
            var linkReply = new LinkReply
            {
                Id = link.Id,
                Url = link.Url.ToString(),
            };
            linkReply.Tags.AddRange(link.Tags);
            reply.Links.Add(linkReply);
        }

        _logger.LogInformation("Links retrieved via gRPC for chat {ChatId}: {Count}",
            request.TgChatId, result.Value.Size);

        return reply;
    }

    public override async Task<LinkReply> AddLink(
        AddLinkReq request,
        ServerCallContext context)
    {
        var addRequest = new AddLinkRequest(new Uri(request.Link), request.Tags.ToList());
        var result = await _linkService.AddLinkAsync(request.TgChatId, addRequest, context.CancellationToken);

        if (result.IsFailure)
        {
            ThrowRpcException(result.Error);
        }

        var reply = new LinkReply
        {
            Id = result.Value.Id,
            Url = result.Value.Url.ToString(),
        };
        reply.Tags.AddRange(result.Value.Tags);

        _logger.LogInformation("Link added via gRPC for chat {ChatId}: {Url}",
            request.TgChatId, request.Link);

        return reply;
    }

    public override async Task<LinkReply> RemoveLink(
        RemoveLinkReq request,
        ServerCallContext context)
    {
        var removeRequest = new RemoveLinkRequest(new Uri(request.Link));
        var result = await _linkService.RemoveLinkAsync(request.TgChatId, removeRequest, context.CancellationToken);

        if (result.IsFailure)
        {
            ThrowRpcException(result.Error);
        }

        var reply = new LinkReply
        {
            Id = result.Value.Id,
            Url = result.Value.Url.ToString(),
        };
        reply.Tags.AddRange(result.Value.Tags);

        _logger.LogInformation("Link removed via gRPC for chat {ChatId}: {Url}",
            request.TgChatId, request.Link);

        return reply;
    }

    private static void ThrowRpcException(Failure failure)
    {
        var errors = failure.ToArray();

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

        var detail = JsonSerializer.Serialize(errors);

        throw new RpcException(new Status(statusCode, detail));
    }
}
