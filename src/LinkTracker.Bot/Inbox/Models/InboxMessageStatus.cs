namespace LinkTracker.Bot.Inbox.Models;

public enum InboxMessageStatus
{
    Created,
    Processed,
    ProcessingFailed,
    Exhausted,
    DlqPublished,
}
