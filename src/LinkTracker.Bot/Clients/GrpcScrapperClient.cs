using System.Text.Json;
using CSharpFunctionalExtensions;
using Grpc.Core;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using LinkTracker.Shared.Protos.Scrapper;

namespace LinkTracker.Bot.Clients;

public class GrpcScrapperClient : IScrapperClient
{
    private readonly ScrapperService.ScrapperServiceClient _grpcClient;
    private readonly ILogger<GrpcScrapperClient> _logger;

    public GrpcScrapperClient(
        ScrapperService.ScrapperServiceClient grpcClient,
        ILogger<GrpcScrapperClient> logger)
    {
        _grpcClient = grpcClient;
        _logger = logger;
    }

    public async Task<UnitResult<Failure>> RegisterChatAsync(long chatId, CancellationToken ct = default)
    {
        try
        {
            await _grpcClient.RegisterChatAsync(
                new ChatIdRequest { Id = chatId },
                cancellationToken: ct);

            return UnitResult.Success<Failure>();
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "gRPC RegisterChat failed for chatId={ChatId}, status={StatusCode}", chatId, ex.StatusCode);
            return MapRpcException(ex);
        }
    }

    public async Task<UnitResult<Failure>> DeleteChatAsync(long chatId, CancellationToken ct = default)
    {
        try
        {
            await _grpcClient.DeleteChatAsync(
                new ChatIdRequest { Id = chatId },
                cancellationToken: ct);

            return UnitResult.Success<Failure>();
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "gRPC DeleteChat failed for chatId={ChatId}, status={StatusCode}", chatId, ex.StatusCode);
            return MapRpcException(ex);
        }
    }

    public async Task<Result<ListLinksResponse, Failure>> GetLinksAsync(long chatId, CancellationToken ct = default)
    {
        try
        {
            var reply = await _grpcClient.GetLinksAsync(
                new GetLinksRequest { TgChatId = chatId },
                cancellationToken: ct);

            return MapListLinksReply(reply);
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "gRPC GetLinks failed for chatId={ChatId}, status={StatusCode}", chatId, ex.StatusCode);
            return MapRpcException(ex);
        }
    }

    public async Task<Result<LinkResponse, Failure>> AddLinkAsync(
        long chatId,
        AddLinkRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var grpcRequest = new AddLinkReq
            {
                TgChatId = chatId,
                Link = request.Link.ToString(),
            };
            grpcRequest.Tags.AddRange(request.Tags);

            var reply = await _grpcClient.AddLinkAsync(grpcRequest, cancellationToken: ct);

            return MapLinkReply(reply);
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "gRPC AddLink failed for chatId={ChatId}, link={Link}, status={StatusCode}", chatId, request.Link, ex.StatusCode);
            return MapRpcException(ex);
        }
    }

    public async Task<Result<LinkResponse, Failure>> RemoveLinkAsync(
        long chatId,
        RemoveLinkRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var grpcRequest = new RemoveLinkReq
            {
                TgChatId = chatId,
                Link = request.Link.ToString(),
            };

            var reply = await _grpcClient.RemoveLinkAsync(grpcRequest, cancellationToken: ct);

            return MapLinkReply(reply);
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "gRPC RemoveLink failed for chatId={ChatId}, link={Link}, status={StatusCode}", chatId, request.Link, ex.StatusCode);
            return MapRpcException(ex);
        }
    }

    private static LinkResponse MapLinkReply(LinkReply reply)
    {
        return new LinkResponse(
            reply.Id,
            new Uri(reply.Url),
            reply.Tags.ToList());
    }

    private static ListLinksResponse MapListLinksReply(ListLinksReply reply)
    {
        return new ListLinksResponse(
            reply.Links.Select(MapLinkReply).ToList(),
            reply.Size
        );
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
