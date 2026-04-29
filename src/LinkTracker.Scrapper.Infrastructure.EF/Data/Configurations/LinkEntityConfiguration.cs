using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Configurations;

public class LinkEntityConfiguration : IEntityTypeConfiguration<LinkEntity>
{
    public void Configure(EntityTypeBuilder<LinkEntity> builder)
    {
        builder.ToTable("links");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("id");
        builder.Property(l => l.Url).HasColumnName("url").IsRequired();
        builder.Property(l => l.LastCheckedAt).HasColumnName("last_checked_at").IsRequired();
        builder.Property(l => l.LastUpdatedAt).HasColumnName("last_updated_at");
        builder.HasIndex(l => l.Url).IsUnique();
    }
}
