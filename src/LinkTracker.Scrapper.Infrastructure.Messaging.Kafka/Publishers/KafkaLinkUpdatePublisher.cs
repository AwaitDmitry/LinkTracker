using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Messaging;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Configuration;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Error = LinkTracker.Shared.Errors.Error;

namespace LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Publishers;

public class KafkaLinkUpdatePublisher : ILinkUpdatePublisher
{
    private const string IdempotencyHeaderName = "idempotency-key";
    private const string CreatedAtHeaderName = "created-at";
    private const string MessageTypeHeaderName = "message-type";
    private const string LinkUpdatedMessageType = "link-updated";

    private readonly IProducer<string, string> _producer;
    private readonly KafkaProducerOptions _options;
    private readonly ILogger<KafkaLinkUpdatePublisher> _logger;

    public KafkaLinkUpdatePublisher(
        IProducer<string, string> producer,
        IOptions<KafkaProducerOptions> options,
        ILogger<KafkaLinkUpdatePublisher> logger)
    {
        _producer = producer;
        _options = options.Value;
        _logger = logger;
    }

    public Task<UnitResult<Failure>> PublishAsync(
        LinkUpdatePublishRequest request,
        CancellationToken ct = default)
    {
        return PublishCoreAsync(
            CreateMessage(request),
            request.Notification.Url.ToString(),
            isOutboxMessage: false,
            ct);
    }

    public Task<UnitResult<Failure>> PublishAsync(
        OutboxMessage message,
        CancellationToken ct = default)
    {
        var kafkaMessageResult = TryCreateMessage(message);
        if (kafkaMessageResult.IsFailure)
        {
            return Task.FromResult(UnitResult.Failure(kafkaMessageResult.Error));
        }

        return PublishCoreAsync(
            kafkaMessageResult.Value,
            $"linkId={message.LinkId}",
            isOutboxMessage: true,
            ct);
    }

    private async Task<UnitResult<Failure>> PublishCoreAsync(
        Message<string, string> message,
        string messageTarget,
        bool isOutboxMessage,
        CancellationToken ct)
    {
        try
        {
            var result = await _producer.ProduceAsync(_options.Topic, message, ct);

            if (result.Status != PersistenceStatus.Persisted)
            {
                LogPublishNotPersisted(messageTarget, message.Key, result.Status, isOutboxMessage);

                return Error.Failure(null, $"Kafka: не удалось опубликовать сообщение. Status = {result.Status}");
            }

            _logger.LogDebug(
                "Kafka message published. Message target: {MessageTarget}, Message key: {MessageKey}, Topic: {Topic}",
                messageTarget,
                message.Key,
                _options.Topic);

            return UnitResult.Success<Failure>();
        }
        catch (ProduceException<string, string> ex)
        {
            LogPublishException(messageTarget, ex, isOutboxMessage);

            return Error.Failure(null, $"Kafka: исключительная ситуация при публикации сообщения: {ex.Error.Reason} (Code: {ex.Error.Code})");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogUnexpectedPublishException(messageTarget, ex, isOutboxMessage);

            return Error.Failure(null, $"Kafka: неожиданная ошибка: {ex.Message}");
        }
    }

    private void LogPublishNotPersisted(
        string messageTarget,
        string messageKey,
        PersistenceStatus status,
        bool isOutboxMessage)
    {
        if (isOutboxMessage)
        {
            _logger.LogDebug(
                "Kafka message was not persisted. Message target: {MessageTarget}, Message key: {MessageKey}, Topic: {Topic}, Status: {Status}",
                messageTarget,
                messageKey,
                _options.Topic,
                status);
            return;
        }

        _logger.LogError(
            "Kafka message was not persisted. Message target: {MessageTarget}, Message key: {MessageKey}, Topic: {Topic}, Status: {Status}",
            messageTarget,
            messageKey,
            _options.Topic,
            status);
    }

    private void LogPublishException(
        string messageTarget,
        ProduceException<string, string> exception,
        bool isOutboxMessage)
    {
        if (isOutboxMessage)
        {
            _logger.LogDebug(
                exception,
                "Kafka publish failed. Message target: {MessageTarget}, Topic: {Topic}, Reason: {Reason}, Code: {Code}",
                messageTarget,
                _options.Topic,
                exception.Error.Reason,
                exception.Error.Code);
            return;
        }

        _logger.LogError(
            exception,
            "Kafka publish failed. Message target: {MessageTarget}, Topic: {Topic}, Reason: {Reason}, Code: {Code}",
            messageTarget,
            _options.Topic,
            exception.Error.Reason,
            exception.Error.Code);
    }

    private void LogUnexpectedPublishException(
        string messageTarget,
        Exception exception,
        bool isOutboxMessage)
    {
        if (isOutboxMessage)
        {
            _logger.LogDebug(
                exception,
                "Kafka publish failed with unexpected exception. Message target: {MessageTarget}, Topic: {Topic}, Error: {Error}",
                messageTarget,
                _options.Topic,
                exception.Message);
            return;
        }

        _logger.LogCritical(
            exception,
            "Kafka publish failed with unexpected exception. Message target: {MessageTarget}, Topic: {Topic}, Error: {Error}",
            messageTarget,
            _options.Topic,
            exception.Message);
    }

    private static Message<string, string> CreateMessage(LinkUpdatePublishRequest request)
    {
        var key = request.Notification.Id.ToString();
        var payload = JsonSerializer.Serialize(request.Notification);
        var headers = new Headers
        {
            { IdempotencyHeaderName, Encoding.UTF8.GetBytes(request.IdempotencyKey.ToString()) },
            { CreatedAtHeaderName, Encoding.UTF8.GetBytes(request.CreatedAt.ToString("O")) },
            { MessageTypeHeaderName, Encoding.UTF8.GetBytes(LinkUpdatedMessageType) },
        };

        return new Message<string, string>
        {
            Key = key,
            Value = payload,
            Headers = headers,
        };
    }

    private static Result<Message<string, string>, Failure> TryCreateMessage(OutboxMessage message)
    {
        var headers = new Headers();

        foreach (var rawHeader in message.Headers)
        {
            var separatorIndex = rawHeader.IndexOf('_');
            if (separatorIndex <= 0)
            {
                return Error.Validation(
                    "kafka.outbox.header.is.invalid",
                    $"Invalid outbox header format: {rawHeader}",
                    nameof(OutboxMessage.Headers)).ToFailure();
            }

            var headerName = rawHeader[..separatorIndex];
            var headerValue = rawHeader[(separatorIndex + 1)..];

            headers.Add(headerName, Encoding.UTF8.GetBytes(headerValue));
        }

        return Result.Success<Message<string, string>, Failure>(
            new Message<string, string>
            {
                Key = message.LinkId.ToString(),
                Value = message.Payload,
                Headers = headers,
            });
    }
}
