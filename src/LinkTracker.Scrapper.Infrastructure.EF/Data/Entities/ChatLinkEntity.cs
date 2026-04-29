namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;

public class ChatLinkEntity
{
    public long ChatId { get; set; }

    public ChatEntity Chat { get; set; } = null!;

    public long LinkId { get; set; }

    public LinkEntity Link { get; set; } = null!;
}
