namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;

public class LinkTagEntity
{
    public long LinkId { get; set; }

    public LinkEntity Link { get; set; } = null!;

    public long TagId { get; set; }

    public TagEntity Tag { get; set; } = null!;

    public long ChatId { get; set; }

    public ChatEntity Chat { get; set; } = null!;
}
