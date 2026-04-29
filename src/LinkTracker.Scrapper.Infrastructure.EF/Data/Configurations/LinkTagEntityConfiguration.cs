using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Configurations;

public class LinkTagEntityConfiguration : IEntityTypeConfiguration<LinkTagEntity>
{
    public void Configure(EntityTypeBuilder<LinkTagEntity> builder)
    {
        builder.ToTable("link_tag");
        builder.HasKey(lt => new { lt.LinkId, lt.TagId, lt.ChatId });
        builder.Property(lt => lt.LinkId).HasColumnName("link_id");
        builder.Property(lt => lt.TagId).HasColumnName("tag_id");
        builder.Property(lt => lt.ChatId).HasColumnName("chat_id");

        builder.HasOne(lt => lt.Link)
            .WithMany(l => l.LinkTags)
            .HasForeignKey(lt => lt.LinkId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lt => lt.Tag)
            .WithMany(t => t.LinkTags)
            .HasForeignKey(lt => lt.TagId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lt => lt.Chat)
            .WithMany(c => c.LinkTags)
            .HasForeignKey(lt => lt.ChatId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(lt => lt.LinkId);
        builder.HasIndex(lt => lt.ChatId);
        builder.HasIndex(lt => new { lt.LinkId, lt.ChatId });
    }
}
