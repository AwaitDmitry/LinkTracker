using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Abstractions.Messaging;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Application.Configuration;
using LinkTracker.Scrapper.Application.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Application.Services.OutBoxDispatching;

public class OutboxDispatchProcessor(
    IOutboxRepository outboxRepository,
    ILinkUpdatePublisher linkUpdatePublisher,
    IOutboxRetryPolicy retryPolicy,
    TimeProvider timeProvider,
    IOptions<OutboxDispatcherOptions> dispatcherOptions,
    ILogger<OutboxDispatchProcessor> logger) : IOutboxDispatchProcessor
{
    public async Task DispatchPendingMessagesAsync(CancellationToken ct)
    {
        var options = dispatcherOptions.Value;
        var availableBefore = timeProvider.GetUtcNow();
        var messages = await outboxRepository.GetPendingMessagesAsync(options.BatchSize, availableBefore, ct);

        if (messages.Count == 0)
        {
            logger.LogDebug("Outbox dispatcher don`t found pending messages.");
            return;
        }

        logger.LogInformation(
            "Outbox batch processing started. Requested Batch Size: {RequestedBatchSize}, Batch Size: {BatchSize}",
            options.BatchSize,
            messages.Count);

        var batchResult = await ProcessBatchAsync(messages, ct);
        var completedAt = timeProvider.GetUtcNow();

        try
        {
            await outboxRepository.CompleteBatchAsync(
                batchResult.SentMessageIds,
                batchResult.FailedMessages,
                completedAt,
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "Outbox batch completion failed. " +
                "Processed Count: {ProcessedCount}, " +
                "Sent Count: {SentCount}, " +
                "Failed Count: {FailedCount}, " +
                "Exhausted Count: {ExhaustedCount}",
                messages.Count,
                batchResult.SentCount,
                batchResult.FailedCount,
                batchResult.ExhaustedCount);
            throw;
        }

        LogBatchCompletion(batchResult, messages.Count);
    }

    private async Task<DispatchBatchResult> ProcessBatchAsync(
        IReadOnlyCollection<OutboxMessage> messages,
        CancellationToken ct)
    {
        var batchResult = new DispatchBatchResult(messages.Count);

        foreach (var message in messages)
        {
            var messageResult = await ProcessMessageAsync(message, ct);

            switch (messageResult)
            {
                case DispatchMessageResult.Sent sent:
                    batchResult.AddSuccess(sent.MessageId);
                    break;

                case DispatchMessageResult.Failed failed:
                    batchResult.AddFailure(failed.RetryDecision.FailureUpdate);
                    break;
            }
        }

        return batchResult;
    }

    private async Task<DispatchMessageResult> ProcessMessageAsync(
        OutboxMessage message,
        CancellationToken ct)
    {
        var publishResult = await linkUpdatePublisher.PublishAsync(message, ct);

        if (publishResult.IsSuccess)
        {
            return new DispatchMessageResult.Sent(message.Id);
        }

        var errorMessage = publishResult.Error.FirstOrDefault()!.Message;

        var retryDecision = CreateRetryDecision(
            message,
            errorMessage,
            timeProvider.GetUtcNow());

        LogMessageFailure(message, retryDecision);
        return new DispatchMessageResult.Failed(retryDecision);
    }

    private void LogMessageFailure(
        OutboxMessage message,
        RetryDecision retryDecision)
    {
        if (retryDecision.Status == OutboxMessageStatus.Exhausted)
        {
            logger.LogWarning(
                "Outbox message exhausted." +
                " Message Id: {MessageId}," +
                " Link Id: {LinkId}," +
                " Retry Count: {RetryCount}," +
                " Event Type: {EventType}," +
                " Last Error: {LastError}",
                message.Id,
                message.LinkId,
                retryDecision.NextRetryCount,
                message.EventType,
                retryDecision.ErrorMessage);
            return;
        }

        logger.LogDebug(
            "Outbox message dispatch failed." +
            " Message Id: {MessageId}," +
            " Retry Count: {RetryCount}," +
            " Status: {Status}," +
            " Next Attempt At: {NextAttemptAt}," +
            " Error: {Error}",
            message.Id,
            retryDecision.NextRetryCount,
            retryDecision.Status,
            retryDecision.NextAttemptAt,
            retryDecision.ErrorMessage);
    }

    private void LogBatchCompletion(
        DispatchBatchResult batchResult,
        int processedCount)
    {
        var exhaustedCount = batchResult.ExhaustedCount;

        if (batchResult.FailedCount == 0)
        {
            logger.LogInformation(
                "Outbox dispatch batch completed." +
                " Processed Count: {ProcessedCount}," +
                " Sent Count: {SentCount}," +
                " Failed Count: {FailedCount}," +
                " Exhausted Count: {ExhaustedCount}",
                processedCount,
                batchResult.SentCount,
                batchResult.FailedCount,
                exhaustedCount);
            return;
        }

        logger.LogWarning(
            "Outbox dispatch batch completed with failures. " +
            "Processed Count: {ProcessedCount}, " +
            "Sent Count: {SentCount}, " +
            "Failed Count: {FailedCount}, " +
            "Exhausted Count: {ExhaustedCount}",
            processedCount,
            batchResult.SentCount,
            batchResult.FailedCount,
            exhaustedCount);
    }

    private RetryDecision CreateRetryDecision(
        OutboxMessage message,
        string errorMessage,
        DateTimeOffset failureAt)
    {
        var nextRetryCount = message.RetryCount + 1;
        var canRetry = retryPolicy.CanRetry(nextRetryCount);
        var targetStatus = canRetry
            ? OutboxMessageStatus.Failed
            : OutboxMessageStatus.Exhausted;
        DateTimeOffset? nextAttemptAt = canRetry
            ? retryPolicy.GetNextAttemptAt(nextRetryCount, failureAt)
            : null;
        var failureUpdate = new OutboxFailureUpdate(
            message.Id,
            errorMessage,
            nextAttemptAt,
            targetStatus);

        return new RetryDecision(nextRetryCount, failureUpdate);
    }

    private class DispatchBatchResult
    {
        public DispatchBatchResult(int capacity)
        {
            SentMessageIds = new List<long>(capacity);
            FailedMessages = new List<OutboxFailureUpdate>(capacity);
        }

        public List<long> SentMessageIds { get; }

        public List<OutboxFailureUpdate> FailedMessages { get; }

        public int SentCount => SentMessageIds.Count;

        public int FailedCount => FailedMessages.Count;

        public int ExhaustedCount { get; private set; }

        public void AddSuccess(long messageId)
        {
            SentMessageIds.Add(messageId);
        }

        public void AddFailure(OutboxFailureUpdate failureUpdate)
        {
            FailedMessages.Add(failureUpdate);

            if (failureUpdate.Status == OutboxMessageStatus.Exhausted)
            {
                ExhaustedCount++;
            }
        }
    }

    private abstract record DispatchMessageResult
    {
        public record Sent(long MessageId) : DispatchMessageResult;
        public record Failed(RetryDecision RetryDecision) : DispatchMessageResult;
    }

    private record RetryDecision(
        int NextRetryCount,
        OutboxFailureUpdate FailureUpdate)
    {
        public OutboxMessageStatus Status => FailureUpdate.Status;
        public DateTimeOffset? NextAttemptAt => FailureUpdate.NextAttemptAt;
        public string ErrorMessage => FailureUpdate.ErrorMessage;
    }
}
