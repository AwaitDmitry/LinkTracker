using System.Text.Json;
using Confluent.Kafka;
using CSharpFunctionalExtensions;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Infrastructure.Messaging.Kafka.Models;
using LinkTracker.Bot.Inbox;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Options;
using Error = LinkTracker.Shared.Errors.Error;

namespace LinkTracker.Bot.Infrastructure.Messaging.Kafka.Publishers;

public class KafkaDlqPublisher(
    IOptions<KafkaDlqOptions> options,
    TimeProvider timeProvider,
    ILogger<KafkaDlqPublisher> logger) : IDlqPublisher, IDisposable
{
    private readonly KafkaDlqOptions _options = options.Value;
    private IProducer<string, string>? _producer;

    public async Task<UnitResult<Failure>> PublishAsync(DlqPublishRequest request, CancellationToken ct = default)
    {
        var producerResult = GetOrCreateProducer();
        if (producerResult.IsFailure)
        {
            return producerResult.Error;
        }

        var dlqModel = new DlqModel(
            Source: request.Source,
            Reason: request.Reason,
            ErrorMessage: request.ErrorMessage,
            Payload: request.Payload,
            Headers: request.Headers,
            MessageKey: request.MessageKey,
            SourceTopic: request.SourceTopic,
            SourcePartition: request.SourcePartition,
            SourceOffset: request.SourceOffset,
            IdempotencyKey: request.IdempotencyKey,
            RetryCount: request.RetryCount,
            ErrorMessages: request.ErrorMessages?.ToArray() ?? [],
            PublishedAt: timeProvider.GetUtcNow());

        var message = new Message<string, string>
        {
            Key = request.MessageKey ?? Guid.NewGuid().ToString(),
            Value = JsonSerializer.Serialize(dlqModel),
        };

        try
        {
            var result = await producerResult.Value.ProduceAsync(_options.Topic, message, ct);

            if (result.Status != PersistenceStatus.Persisted)
            {
                logger.LogError(
                    "DLQ publish was not persisted. Topic: {Topic}, Key: {Key}, Status: {Status}",
                    _options.Topic,
                    message.Key,
                    result.Status);

                return Error.Failure(
                    "kafka.dlq.publish.not_persisted",
                    $"DLQ publish was not persisted. Topic: {_options.Topic}, Status: {result.Status}");
            }

            logger.LogInformation(
                "DLQ message published. Topic: {Topic}, Key: {Key}, Status: {Status}",
                _options.Topic,
                message.Key,
                result.Status);

            return UnitResult.Success<Failure>();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "DLQ publish failed with unexpected exception. Topic: {Topic}, Key: {Key}, Error: {Error}",
                _options.Topic,
                message.Key,
                ex.Message);

            return Error.Failure(
                "kafka.dlq.publish.failed",
                $"DLQ publish failed: {ex.Message}");
        }
    }

    private Result<IProducer<string, string>, Failure> GetOrCreateProducer()
    {
        if (_producer is not null)
        {
            return Result.Success<IProducer<string, string>, Failure>(_producer);
        }

        if (string.IsNullOrWhiteSpace(_options.BootstrapServers)
            || string.IsNullOrWhiteSpace(_options.Topic)
            || string.IsNullOrWhiteSpace(_options.ClientId))
        {
            logger.LogCritical(
                "Kafka DLQ publisher is not configured. Section: {Section}",
                KafkaDlqOptions.SectionName);

            return Error.Failure(
                "kafka.dlq.is_not_configured",
                $"Kafka DLQ publisher is not configured. Section: {KafkaDlqOptions.SectionName}");
        }

        var config = Configuration.ProducerConfigMapper.FromOptions(_options);
        _producer = new ProducerBuilder<string, string>(config).Build();
        return Result.Success<IProducer<string, string>, Failure>(_producer);
    }

    public void Dispose()
    {
        _producer?.Flush(TimeSpan.FromSeconds(5));
        _producer?.Dispose();
        _producer = null;
    }
}
