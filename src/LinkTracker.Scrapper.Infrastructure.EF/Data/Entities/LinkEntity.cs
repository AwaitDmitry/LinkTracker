namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;

public class LinkEntity
{
    public long Id { get; set; }

    public string Url { get; set; } = null!;

    public DateTime LastCheckedAt { get; set; }

    public DateTime? LastUpdatedAt { get; set; }

    public ICollection<ChatLinkEntity> ChatLinks { get; set; } = [];

    public ICollection<LinkTagEntity> LinkTags { get; set; } = [];
}
