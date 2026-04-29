namespace LinkTracker.Scrapper.Application.Models;

public enum OutboxMessageStatus
{
    Created,
    Sent,
    Failed,
    Exhausted,
}
