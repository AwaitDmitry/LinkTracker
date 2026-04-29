namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;

public class TagEntity
{
    public long Id { get; set; }

    public string Name { get; set; } = null!;

    public ICollection<LinkTagEntity> LinkTags { get; set; } = [];
}
