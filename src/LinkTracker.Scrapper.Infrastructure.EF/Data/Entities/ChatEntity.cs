namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;

public class ChatEntity
{
    public long ChatId { get; set; }

    public ICollection<ChatLinkEntity> ChatLinks { get; set; } = [];

    public ICollection<LinkTagEntity> LinkTags { get; set; } = [];
}
