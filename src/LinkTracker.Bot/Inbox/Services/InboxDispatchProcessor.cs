using System.Text.Json;
using CSharpFunctionalExtensions;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Inbox.Models;
using LinkTracker.Bot.Repositories;
using LinkTracker.Bot.Services;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Inbox.Services;

public class InboxDispatchProcessor(
    IInboxRepository inboxRepository,
    IBotUpdateService botUpdateService,
    IDlqPublisher dlqPublisher,
    IInboxRetryPolicy retryPolicy,
    TimeProvider timeProvider,
    IOptions<InboxDispatcherOptions> dispatcherOptions,
    ILogger<InboxDispatchProcessor> logger) : IInboxDispatchProcessor
{
    private static readonly JsonSerializerOptions JsonSerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public async Task<UnitResult<Failure>> DispatchPendingMessagesAsync(CancellationToken ct = default)
    {
        var options = dispatcherOptions.Value;

        var batchDispatchResult = await DispatchPendingBatchAsync(options, ct);
        if (batchDispatchResult.IsFailure)
        {
            return batchDispatchResult.Error;
        }

        return await PublishExhaustedMessagesToDlqAsync(options.BatchSize, ct);
    }

    private async Task<UnitResult<Failure>> DispatchPendingBatchAsync(
        InboxDispatcherOptions options,
        CancellationToken ct)
    {
        var availableBefore = timeProvider.GetUtcNow();
        var messagesResult = await GetPendingMessagesAsync(options.BatchSize, availableBefore, ct);
        if (messagesResult.IsFailure)
        {
            return messagesResult.Error;
        }

        var messages = messagesResult.Value;
        if (messages.Count == 0)
        {
            logger.LogDebug("Inbox dispatcher didn't find pending messages");
            return UnitResult.Success<Failure>();
        }

        logger.LogInformation(
            "Inbox batch processing started. Requested Batch Size: {RequestedBatchSize}, Batch Size: {BatchSize}",
            options.BatchSize,
            messages.Count);

        var batchResult = await ProcessBatchAsync(messages, ct);
        var completedAt = timeProvider.GetUtcNow();

        var completionResult = await CompleteBatchAsync(
            batchResult.ProcessedMessageIds,
            batchResult.FailedMessages,
            completedAt,
            messages.Count,
            batchResult,
            ct);

        if (completionResult.IsFailure)
        {
            return completionResult.Error;
        }

        logger.LogInformation(
            "Inbox dispatch completed. Processed Count: {ProcessedCount}, Success Count: {SuccessCount}, Failed Count: {FailedCount}, Exhausted Count: {ExhaustedCount}",
            messages.Count,
            batchResult.SuccessCount,
            batchResult.FailedCount,
            batchResult.ExhaustedCount);

        return UnitResult.Success<Failure>();
    }

    private async Task<DispatchBatchResult> ProcessBatchAsync(
        IReadOnlyCollection<InboxMessage> messages,
        CancellationToken ct)
    {
        var batchResult = new DispatchBatchResult(messages.Count);

        foreach (var message in messages)
        {
            var messageResult = await ProcessMessageAsync(message, ct);

            switch (messageResult)
            {
                case DispatchMessageResult.Processed processed:
                    batchResult.AddSuccess(processed.MessageId);
                    break;

                case DispatchMessageResult.Failed failed:
                    batchResult.AddFailure(failed.RetryDecision.FailureUpdate);
                    break;
            }
        }

        return batchResult;
    }

    private async Task<DispatchMessageResult> ProcessMessageAsync(
        InboxMessage message,
        CancellationToken ct)
    {
        var updateResult = DeserializePayload(message.Payload);
        if (updateResult.IsFailure)
        {
            var validationDecision = CreateNonRetryableDecision(message, GetErrorMessage(updateResult.Error));
            LogMessageFailure(message, validationDecision);
            return new DispatchMessageResult.Failed(validationDecision);
        }

        var processingResult = await ProcessUpdateAsync(updateResult.Value, ct);
        if (processingResult.IsSuccess)
        {
            return new DispatchMessageResult.Processed(message.Id);
        }

        var retryDecision = IsRetryable(processingResult.Error)
            ? CreateRetryableDecision(message, GetErrorMessage(processingResult.Error), timeProvider.GetUtcNow())
            : CreateNonRetryableDecision(message, GetErrorMessage(processingResult.Error));

        LogMessageFailure(message, retryDecision);
        return new DispatchMessageResult.Failed(retryDecision);
    }

    private async Task<UnitResult<Failure>> ProcessUpdateAsync(LinkUpdate update, CancellationToken ct)
    {
        try
        {
            return await botUpdateService.ProcessUpdateAsync(update, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Inbox message processing failed with unexpected exception. Url: {Url}",
                update.Url);

            return Error.Failure(
                "inbox.dispatch.processing.failed",
                $"Unexpected processing exception: {ex.Message}");
        }
    }

    private void LogMessageFailure(InboxMessage message, RetryDecision retryDecision)
    {
        if (retryDecision.Status == InboxMessageStatus.Exhausted)
        {
            logger.LogWarning(
                "Inbox message exhausted. Message Id: {MessageId}, Retry Count: {RetryCount}, Status: {Status}, Last Error: {LastError}",
                message.Id,
                retryDecision.NextRetryCount,
                retryDecision.Status,
                retryDecision.ErrorMessage);
            return;
        }

        logger.LogDebug(
            "Inbox message dispatch failed. Message Id: {MessageId}, Retry Count: {RetryCount}, Status: {Status}, Next Attempt At: {NextAttemptAt}, Error: {Error}",
            message.Id,
            retryDecision.NextRetryCount,
            retryDecision.Status,
            retryDecision.NextAttemptAt,
            retryDecision.ErrorMessage);
    }

    private RetryDecision CreateRetryableDecision(
        InboxMessage message,
        string errorMessage,
        DateTimeOffset failureAt)
    {
        var nextRetryCount = message.RetryCount + 1;
        var canRetry = retryPolicy.CanRetry(nextRetryCount);

        if (!canRetry)
        {
            return CreateDecision(message.Id, nextRetryCount, errorMessage, null, InboxMessageStatus.Exhausted);
        }

        var nextAttemptAt = retryPolicy.GetNextAttemptAt(nextRetryCount, failureAt);
        return CreateDecision(message.Id, nextRetryCount, errorMessage, nextAttemptAt, InboxMessageStatus.ProcessingFailed);
    }

    private RetryDecision CreateNonRetryableDecision(InboxMessage message, string errorMessage)
    {
        var nextRetryCount = message.RetryCount + 1;
        return CreateDecision(message.Id, nextRetryCount, errorMessage, null, InboxMessageStatus.Exhausted);
    }

    private async Task<UnitResult<Failure>> PublishExhaustedMessagesToDlqAsync(int batchSize, CancellationToken ct)
    {
        var exhaustedMessagesResult = await GetPendingDlqMessagesAsync(batchSize, ct);
        if (exhaustedMessagesResult.IsFailure)
        {
            return exhaustedMessagesResult.Error;
        }

        var exhaustedMessages = exhaustedMessagesResult.Value;
        if (exhaustedMessages.Count == 0)
        {
            return UnitResult.Success<Failure>();
        }

        logger.LogInformation(
            "Inbox exhausted DLQ publish batch started. Batch Size: {BatchSize}",
            exhaustedMessages.Count);

        var publishedCount = 0;
        var markedCount = 0;
        var errors = new List<Error>();

        foreach (var exhaustedMessage in exhaustedMessages)
        {
            var publishResult = await PublishExhaustedMessageToDlqAsync(exhaustedMessage, ct);
            if (publishResult.IsFailure)
            {
                logger.LogError(
                    "Exhausted inbox message DLQ publish failed. Message Id: {MessageId}, IdempotencyKey: {IdempotencyKey}, Retry Count: {RetryCount}, Error: {Error}",
                    exhaustedMessage.Id,
                    exhaustedMessage.IdempotencyKey,
                    exhaustedMessage.RetryCount,
                    GetErrorMessage(publishResult.Error));

                errors.AddRange(publishResult.Error);
                continue;
            }

            publishedCount++;

            var markResult = await MarkDlqPublishedAsync(
                exhaustedMessage.Id,
                timeProvider.GetUtcNow(),
                ct);

            if (markResult.IsFailure)
            {
                logger.LogError(
                    "Exhausted inbox message published to DLQ but state update failed. Message Id: {MessageId}, IdempotencyKey: {IdempotencyKey}, Error: {Error}",
                    exhaustedMessage.Id,
                    exhaustedMessage.IdempotencyKey,
                    GetErrorMessage(markResult.Error));

                errors.AddRange(markResult.Error);
                continue;
            }

            markedCount++;

            logger.LogWarning(
                "Exhausted inbox message published to DLQ. Message Id: {MessageId}, IdempotencyKey: {IdempotencyKey}, Retry Count: {RetryCount}",
                exhaustedMessage.Id,
                exhaustedMessage.IdempotencyKey,
                exhaustedMessage.RetryCount);
        }

        logger.LogInformation(
            "Inbox exhausted DLQ publish batch completed. Batch Size: {BatchSize}, Published Count: {PublishedCount}, Marked Count: {MarkedCount}",
            exhaustedMessages.Count,
            publishedCount,
            markedCount);

        return errors.Count == 0
            ? UnitResult.Success<Failure>()
            : new Failure(errors);
    }

    private async Task<UnitResult<Failure>> PublishExhaustedMessageToDlqAsync(
        InboxMessage exhaustedMessage,
        CancellationToken ct)
    {
        var headers = InboxHeaderSerializer.Deserialize(exhaustedMessage.Headers);
        var errorMessage = exhaustedMessage.ErrorMessages.LastOrDefault();

        return await dlqPublisher.PublishAsync(
            new DlqPublishRequest(
                Source: "dispatcher",
                Reason: "processing_exhausted",
                Payload: exhaustedMessage.Payload,
                Headers: headers,
                ErrorMessage: errorMessage,
                MessageKey: exhaustedMessage.MessageKey,
                SourceTopic: exhaustedMessage.SourceTopic,
                SourcePartition: exhaustedMessage.SourcePartition,
                SourceOffset: exhaustedMessage.SourceOffset,
                IdempotencyKey: exhaustedMessage.IdempotencyKey,
                RetryCount: exhaustedMessage.RetryCount,
                ErrorMessages: exhaustedMessage.ErrorMessages),
            ct);
    }

    private async Task<Result<IReadOnlyCollection<InboxMessage>, Failure>> GetPendingMessagesAsync(
        int batchSize,
        DateTimeOffset availableBefore,
        CancellationToken ct)
    {
        try
        {
            var messages = await inboxRepository.GetPendingMessagesAsync(batchSize, availableBefore, ct);
            return Result.Success<IReadOnlyCollection<InboxMessage>, Failure>(messages);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Inbox pending messages db failed. Batch Size: {BatchSize}, Available Before: {AvailableBefore}",
                batchSize,
                availableBefore);

            return Error.Failure(
                "inbox.dispatch.db.failed",
                $"Inbox pending messages db failed: {ex.Message}");
        }
    }

    private async Task<UnitResult<Failure>> CompleteBatchAsync(
        IReadOnlyCollection<long> processedMessageIds,
        IReadOnlyCollection<InboxFailureUpdate> failedMessages,
        DateTimeOffset completedAt,
        int processedCount,
        DispatchBatchResult batchResult,
        CancellationToken ct)
    {
        try
        {
            await inboxRepository.CompleteBatchAsync(
                processedMessageIds,
                failedMessages,
                completedAt,
                ct);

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
                "Inbox batch completion failed. Processed Count: {ProcessedCount}, Success Count: {SuccessCount}, Failed Count: {FailedCount}, Exhausted Count: {ExhaustedCount}",
                processedCount,
                batchResult.SuccessCount,
                batchResult.FailedCount,
                batchResult.ExhaustedCount);

            return Error.Failure(
                "inbox.dispatch.complete.batch.failed",
                $"Inbox batch completion failed: {ex.Message}");
        }
    }

    private async Task<Result<IReadOnlyCollection<InboxMessage>, Failure>> GetPendingDlqMessagesAsync(
        int batchSize,
        CancellationToken ct)
    {
        try
        {
            var messages = await inboxRepository.GetPendingDlqMessagesAsync(batchSize, ct);
            return Result.Success<IReadOnlyCollection<InboxMessage>, Failure>(messages);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Inbox pending DLQ messages query failed. Batch Size: {BatchSize}",
                batchSize);

            return Error.Failure(
                "inbox.dispatch.query_dlq.failed",
                $"Inbox pending DLQ messages query failed: {ex.Message}");
        }
    }

    private async Task<UnitResult<Failure>> MarkDlqPublishedAsync(
        long messageId,
        DateTimeOffset publishedAt,
        CancellationToken ct)
    {
        try
        {
            await inboxRepository.MarkDlqPublishedAsync(messageId, publishedAt, ct);
            return UnitResult.Success<Failure>();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Error.Failure(
                "inbox.dispatch.mark_dlq_published.failed",
                $"Inbox DLQ local state update failed: {ex.Message}");
        }
    }

    private static RetryDecision CreateDecision(
        long messageId,
        int nextRetryCount,
        string errorMessage,
        DateTimeOffset? nextAttemptAt,
        InboxMessageStatus status)
    {
        var failureUpdate = new InboxFailureUpdate(
            MessageId: messageId,
            ErrorMessage: errorMessage,
            NextAttemptAt: nextAttemptAt,
            Status: status);

        return new RetryDecision(nextRetryCount, failureUpdate);
    }

    private static Result<LinkUpdate, Failure> DeserializePayload(string payload)
    {
        try
        {
            var linkUpdate = JsonSerializer.Deserialize<LinkUpdate>(payload, JsonSerializerOptions);

            if (linkUpdate is null)
            {
                return Error.Validation(
                    "inbox.dispatch.payload.is.invalid",
                    "Inbox payload deserialized to null.").ToFailure();
            }

            if (linkUpdate.Url is null)
            {
                return Error.Validation(
                    "inbox.dispatch.payload.field.is.required",
                    "Inbox payload field Url is required.",
                    nameof(LinkUpdate.Url)).ToFailure();
            }

            if (linkUpdate.TgChatIds is null || linkUpdate.TgChatIds.Count != 1)
            {
                return Error.Validation(
                    "inbox.dispatch.payload.field.is.invalid",
                    "Inbox payload must contain exactly one chatId.",
                    nameof(LinkUpdate.TgChatIds)).ToFailure();
            }

            return Result.Success<LinkUpdate, Failure>(linkUpdate);
        }
        catch (JsonException ex)
        {
            return Error.Validation(
                "inbox.dispatch.payload.is.invalid",
                $"Inbox payload is not a valid LinkUpdate JSON: {ex.Message}").ToFailure();
        }
    }

    private static bool IsRetryable(Failure failure)
    {
        return failure.All(error => error.Type == ErrorType.Failure);
    }

    private static string GetErrorMessage(Failure failure)
    {
        return string.Join("; ", failure.Select(error => error.Message));
    }

    private class DispatchBatchResult
    {
        public DispatchBatchResult(int capacity)
        {
            ProcessedMessageIds = new List<long>(capacity);
            FailedMessages = new List<InboxFailureUpdate>(capacity);
        }

        public List<long> ProcessedMessageIds { get; }

        public List<InboxFailureUpdate> FailedMessages { get; }

        public int SuccessCount => ProcessedMessageIds.Count;

        public int FailedCount => FailedMessages.Count;

        public int ExhaustedCount { get; private set; }

        public void AddSuccess(long messageId)
        {
            ProcessedMessageIds.Add(messageId);
        }

        public void AddFailure(InboxFailureUpdate failureUpdate)
        {
            FailedMessages.Add(failureUpdate);

            if (failureUpdate.Status == InboxMessageStatus.Exhausted)
            {
                ExhaustedCount++;
            }
        }
    }

    private abstract record DispatchMessageResult
    {
        public record Processed(long MessageId) : DispatchMessageResult;

        public record Failed(RetryDecision RetryDecision) : DispatchMessageResult;
    }

    private record RetryDecision(
        int NextRetryCount,
        InboxFailureUpdate FailureUpdate)
    {
        public InboxMessageStatus Status => FailureUpdate.Status;

        public DateTimeOffset? NextAttemptAt => FailureUpdate.NextAttemptAt;

        public string ErrorMessage => FailureUpdate.ErrorMessage;
    }
}
