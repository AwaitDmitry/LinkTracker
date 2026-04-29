using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using CSharpFunctionalExtensions;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Inbox;
using LinkTracker.Bot.Inbox.Models;
using LinkTracker.Bot.Repositories;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Options;
using Error = LinkTracker.Shared.Errors.Error;

namespace LinkTracker.Bot.Infrastructure.Messaging.Kafka.Consumers;

public class KafkaInboxConsumer(
    IServiceScopeFactory scopeFactory,
    IDlqPublisher dlqPublisher,
    IOptions<KafkaConsumerOptions> options,
    TimeProvider timeProvider,
    ILogger<KafkaInboxConsumer> logger) : IKafkaInboxConsumer, IDisposable
{
    private const string IdempotencyHeaderName = "idempotency-key";
    private const string CreatedAtHeaderName = "created-at";
    private const string MessageTypeHeaderName = "message-type";
    private const string ExpectedMessageType = "link-updated";

    private static readonly JsonSerializerOptions JsonSerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly KafkaConsumerOptions _options = options.Value;
    private IConsumer<string, string>? _consumer;

    public async Task ConsumeAsync(CancellationToken ct = default)
    {
        if (!IsConfigured(_options))
        {
            logger.LogWarning(
                "Kafka inbox consumer is disabled due missing configuration. Section: {Section}",
                KafkaConsumerOptions.SectionName);
            return;
        }

        var consumer = GetOrCreateConsumer();
        consumer.Subscribe(_options.Topic);

        logger.LogInformation(
            "Kafka inbox consumer subscribed. Topic: {Topic}, GroupId: {GroupId}, ClientId: {ClientId}",
            _options.Topic,
            _options.GroupId,
            _options.ClientId);

        while (!ct.IsCancellationRequested)
        {
            ConsumeResult<string, string>? consumeResult = null;

            try
            {
                consumeResult = consumer.Consume(TimeSpan.FromMilliseconds(_options.PollTimeoutMs));

                if (consumeResult is null)
                {
                    continue;
                }

                var handleResult = await HandleMessageAsync(consumer, consumeResult, ct);
                if (handleResult.IsSuccess)
                {
                    continue;
                }

                await RetryMessageAsync(consumer, consumeResult, handleResult.Error, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (ConsumeException ex)
            {
                logger.LogError(
                    ex,
                    "Kafka consume failed. Topic: {Topic}, GroupId: {GroupId}, Reason: {Reason}",
                    _options.Topic,
                    _options.GroupId,
                    ex.Error.Reason);
            }
            catch (Exception ex)
            {
                if (consumeResult is not null)
                {
                    logger.LogError(
                        ex,
                        "Kafka inbox consumer loop failed unexpected. Topic: {Topic}, Partition: {Partition}, Offset: {Offset}",
                        consumeResult.Topic,
                        consumeResult.Partition.Value,
                        consumeResult.Offset.Value);
                }
                else
                {
                    logger.LogError(ex, "Kafka inbox consumer loop failed before receiving a message");
                }

                await Task.Delay(TimeSpan.FromSeconds(1), ct);
            }
        }
    }

    private async Task<UnitResult<Failure>> HandleMessageAsync(
        IConsumer<string, string> consumer,
        ConsumeResult<string, string> consumeResult,
        CancellationToken ct)
    {
        var processResult = await ProcessMessageAsync(consumeResult, ct);
        if (processResult.IsFailure)
        {
            return UnitResult.Failure(processResult.Error);
        }

        return CommitOffset(consumer, consumeResult);
    }

    private async Task<UnitResult<Failure>> ProcessMessageAsync(
        ConsumeResult<string, string> consumeResult,
        CancellationToken ct)
    {
        var headers = ReadHeaders(consumeResult.Message.Headers);
        var payload = consumeResult.Message.Value ?? string.Empty;

        var headerParseResult = ParseHeaders(headers);
        if (headerParseResult.IsFailure)
        {
            return await PublishToDlqAsync(
                source: "consumer",
                reason: "header_validation_failed",
                payload: payload,
                headers: headers,
                messageKey: consumeResult.Message.Key,
                consumeResult: consumeResult,
                idempotencyKey: null,
                failure: headerParseResult.Error,
                ct: ct);
        }

        var linkUpdate = DeserializePayload(payload);
        if (linkUpdate.IsFailure)
        {
            return await PublishToDlqAsync(
                source: "consumer",
                reason: "deserialization_failed",
                payload: payload,
                headers: headers,
                messageKey: consumeResult.Message.Key,
                consumeResult: consumeResult,
                idempotencyKey: headerParseResult.Value.IdempotencyKey,
                failure: linkUpdate.Error,
                ct: ct);
        }

        var payloadValidation = ValidatePayload(linkUpdate.Value);
        if (payloadValidation.IsFailure)
        {
            return await PublishToDlqAsync(
                source: "consumer",
                reason: "validation_failed",
                payload: payload,
                headers: headers,
                messageKey: consumeResult.Message.Key,
                consumeResult: consumeResult,
                idempotencyKey: headerParseResult.Value.IdempotencyKey,
                failure: payloadValidation.Error,
                ct: ct);
        }

        return await InsertToInboxMessageAsync(
            headerParseResult.Value,
            payload,
            headers,
            consumeResult,
            ct);
    }

    private async Task<UnitResult<Failure>> InsertToInboxMessageAsync(
        HeaderParseResult headerParseResult,
        string payload,
        IReadOnlyDictionary<string, string> headers,
        ConsumeResult<string, string> consumeResult,
        CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IInboxRepository>();
            var exists = await repository.ExistsByIdempotencyKeyAsync(headerParseResult.IdempotencyKey, ct);

            if (exists)
            {
                logger.LogInformation(
                    "Kafka inbox duplicate skipped. IdempotencyKey: {IdempotencyKey}, Topic: {Topic}, Partition: {Partition}, Offset: {Offset}",
                    headerParseResult.IdempotencyKey,
                    consumeResult.Topic,
                    consumeResult.Partition.Value,
                    consumeResult.Offset.Value);

                return UnitResult.Success<Failure>();
            }

            var insertedAt = timeProvider.GetUtcNow();
            var inboxMessage = new InboxMessage
            {
                IdempotencyKey = headerParseResult.IdempotencyKey,
                MessageKey = consumeResult.Message.Key,
                MessageType = headerParseResult.MessageType,
                Payload = payload,
                Headers = InboxHeaderSerializer.Serialize(headers),
                ErrorMessages = [],
                CreatedAt = insertedAt,
                NextAttemptAt = insertedAt,
                RetryCount = 0,
                Status = InboxMessageStatus.Created,
                SourceTopic = consumeResult.Topic,
                SourcePartition = consumeResult.Partition.Value,
                SourceOffset = consumeResult.Offset.Value,
            };

            await repository.AddAsync(inboxMessage, ct);

            logger.LogInformation(
                "Kafka message inserted into inbox. InboxMessageId: {InboxMessageId}, IdempotencyKey: {IdempotencyKey}, Topic: {Topic}, Partition: {Partition}, Offset: {Offset}",
                inboxMessage.Id,
                inboxMessage.IdempotencyKey,
                consumeResult.Topic,
                consumeResult.Partition.Value,
                consumeResult.Offset.Value);

            return UnitResult.Success<Failure>();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Kafka inbox inserting failed. Topic: {Topic}, Partition: {Partition}, Offset: {Offset}",
                consumeResult.Topic,
                consumeResult.Partition.Value,
                consumeResult.Offset.Value);

            return Error.Failure(
                "kafka.inbox.insert.failed",
                $"Kafka inbox insert failed: {ex.Message}");
        }
    }

    private UnitResult<Failure> CommitOffset(
        IConsumer<string, string> consumer,
        ConsumeResult<string, string> consumeResult)
    {
        try
        {
            consumer.Commit(consumeResult);
            return UnitResult.Success<Failure>();
        }
        catch (KafkaException ex)
        {
            logger.LogError(
                ex,
                "Kafka commit failed. Topic: {Topic}, Partition: {Partition}, Offset: {Offset}, Reason: {Reason}",
                consumeResult.Topic,
                consumeResult.Partition.Value,
                consumeResult.Offset.Value,
                ex.Message);

            return Error.Failure(
                "kafka.inbox.commit.failed",
                $"Kafka commit failed: {ex.Message}");
        }
    }

    private async Task RetryMessageAsync(
        IConsumer<string, string> consumer,
        ConsumeResult<string, string> consumeResult,
        Failure failure,
        CancellationToken ct)
    {
        var errorMessage = GetErrorMessage(failure);

        logger.LogWarning(
            "Kafka inbox processing will be retried. Topic: {Topic}, Partition: {Partition}, Offset: {Offset}, Error: {Error}",
            consumeResult.Topic,
            consumeResult.Partition.Value,
            consumeResult.Offset.Value,
            errorMessage);

        consumer.Seek(consumeResult.TopicPartitionOffset);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
    }

    private async Task<UnitResult<Failure>> PublishToDlqAsync(
        string source,
        string reason,
        string payload,
        IReadOnlyDictionary<string, string> headers,
        string? messageKey,
        ConsumeResult<string, string> consumeResult,
        Guid? idempotencyKey,
        Failure failure,
        CancellationToken ct)
    {
        var errorMessages = GetErrorMessages(failure);
        var errorMessage = string.Join("; ", errorMessages);

        var publishResult = await dlqPublisher.PublishAsync(
            new DlqPublishRequest(
                Source: source,
                Reason: reason,
                Payload: payload,
                Headers: headers,
                ErrorMessage: errorMessage,
                MessageKey: messageKey,
                SourceTopic: consumeResult.Topic,
                SourcePartition: consumeResult.Partition.Value,
                SourceOffset: consumeResult.Offset.Value,
                IdempotencyKey: idempotencyKey,
                ErrorMessages: errorMessages),
            ct);

        if (publishResult.IsFailure)
        {
            logger.LogError(
                "Kafka DLQ publish failed. Reason: {Reason}, Topic: {Topic}, Partition: {Partition}, Offset: {Offset}, Error: {Error}",
                reason,
                consumeResult.Topic,
                consumeResult.Partition.Value,
                consumeResult.Offset.Value,
                GetErrorMessage(publishResult.Error));

            return publishResult.Error;
        }

        logger.LogWarning(
            "Kafka message successfully sent to DLQ. Reason: {Reason}, Topic: {Topic}, Partition: {Partition}, Offset: {Offset}",
            reason,
            consumeResult.Topic,
            consumeResult.Partition.Value,
            consumeResult.Offset.Value);

        return UnitResult.Success<Failure>();
    }

    private static bool IsConfigured(KafkaConsumerOptions options)
    {
        return !string.IsNullOrWhiteSpace(options.BootstrapServers)
               && !string.IsNullOrWhiteSpace(options.Topic)
               && !string.IsNullOrWhiteSpace(options.GroupId)
               && !string.IsNullOrWhiteSpace(options.ClientId);
    }

    private IConsumer<string, string> GetOrCreateConsumer()
    {
        if (_consumer is not null)
        {
            return _consumer;
        }

        var config = Configuration.ConsumerConfigMapper.FromOptions(_options);
        _consumer = new ConsumerBuilder<string, string>(config).Build();
        return _consumer;
    }

    private static IReadOnlyDictionary<string, string> ReadHeaders(Headers? headers)
    {
        if (headers is null || headers.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var header in headers)
        {
            var rawValue = header.GetValueBytes();
            result[header.Key] = rawValue.Length == 0
                ? string.Empty
                : Encoding.UTF8.GetString(rawValue);
        }

        return result;
    }

    private static Result<HeaderParseResult, Failure> ParseHeaders(IReadOnlyDictionary<string, string> headers)
    {
        if (!headers.TryGetValue(IdempotencyHeaderName, out var idempotencyHeaderValue)
            || string.IsNullOrWhiteSpace(idempotencyHeaderValue))
        {
            return Error.Validation(
                "kafka.inbox.header.is.required",
                "Header idempotency-key is required",
                IdempotencyHeaderName).ToFailure();
        }

        if (!Guid.TryParse(idempotencyHeaderValue, out var idempotencyKey))
        {
            return Error.Validation(
                "kafka.inbox.header.is.invalid",
                "Header idempotency-key must be a valid GUID",
                IdempotencyHeaderName).ToFailure();
        }

        if (!headers.TryGetValue(CreatedAtHeaderName, out var createdAtHeaderValue)
            || string.IsNullOrWhiteSpace(createdAtHeaderValue))
        {
            return Error.Validation(
                "kafka.inbox.header.is.required",
                "Header created-at is required",
                CreatedAtHeaderName).ToFailure();
        }

        if (!DateTimeOffset.TryParse(createdAtHeaderValue, out var createdAt))
        {
            return Error.Validation(
                "kafka.inbox.header.is.invalid",
                "Header created-at must be a valid DateTimeOffset",
                CreatedAtHeaderName).ToFailure();
        }

        if (!headers.TryGetValue(MessageTypeHeaderName, out var messageType)
            || string.IsNullOrWhiteSpace(messageType))
        {
            return Error.Validation(
                "kafka.inbox.header.is.required",
                "Header message-type is required",
                MessageTypeHeaderName).ToFailure();
        }

        if (!string.Equals(messageType, ExpectedMessageType, StringComparison.Ordinal))
        {
            return Error.Validation(
                "kafka.inbox.header.is.invalid",
                $"Header message-type must be '{ExpectedMessageType}'",
                MessageTypeHeaderName).ToFailure();
        }

        return Result.Success<HeaderParseResult, Failure>(
            new HeaderParseResult(idempotencyKey, createdAt, messageType));
    }

    private static Result<LinkUpdate, Failure> DeserializePayload(string payload)
    {
        try
        {
            var linkUpdate = JsonSerializer.Deserialize<LinkUpdate>(payload, JsonSerializerOptions);

            if (linkUpdate is null)
            {
                return Error.Validation(
                    "kafka.inbox.payload.is.invalid",
                    "Payload deserialized to null").ToFailure();
            }

            return Result.Success<LinkUpdate, Failure>(linkUpdate);
        }
        catch (JsonException ex)
        {
            return Error.Validation(
                "kafka.inbox.payload.is.invalid",
                $"Payload is not a valid JSON: {ex.Message}").ToFailure();
        }
    }

    private static UnitResult<Failure> ValidatePayload(LinkUpdate update)
    {
        if (update.Url is null)
        {
            return Error.Validation(
                "kafka.inbox.payload.field.is.required",
                "Payload field Url is required",
                nameof(LinkUpdate.Url)).ToFailure();
        }

        if (update.TgChatIds is null)
        {
            return Error.Validation(
                "kafka.inbox.payload.field.is.required",
                "Payload field TgChatIds is required",
                nameof(LinkUpdate.TgChatIds)).ToFailure();
        }

        if (update.TgChatIds.Count != 1)
        {
            return Error.Validation(
                "kafka.inbox.payload.field.is.invalid",
                "Payload must contain exactly one chatId",
                nameof(LinkUpdate.TgChatIds)).ToFailure();
        }

        return UnitResult.Success<Failure>();
    }

    private record HeaderParseResult(
        Guid IdempotencyKey,
        DateTimeOffset CreatedAt,
        string MessageType);

    private static string[] GetErrorMessages(Failure failure)
    {
        return failure.Select(error => error.Message).ToArray();
    }

    private static string GetErrorMessage(Failure failure)
    {
        return string.Join("; ", GetErrorMessages(failure));
    }

    public void Dispose()
    {
        _consumer?.Close();
        _consumer?.Dispose();
        _consumer = null;
    }
}
