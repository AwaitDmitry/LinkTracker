using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Configurations;

public class ChatLinkEntityConfiguration : IEntityTypeConfiguration<ChatLinkEntity>
{
    public void Configure(EntityTypeBuilder<ChatLinkEntity> builder)
    {
        builder.ToTable("chat_link");
        builder.HasKey(cl => new { cl.ChatId, cl.LinkId });
        builder.Property(cl => cl.ChatId).HasColumnName("chat_id");
        builder.Property(cl => cl.LinkId).HasColumnName("link_id");

        builder.HasOne(cl => cl.Chat)
            .WithMany(c => c.ChatLinks)
            .HasForeignKey(cl => cl.ChatId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(cl => cl.Link)
            .WithMany(l => l.ChatLinks)
            .HasForeignKey(cl => cl.LinkId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(cl => cl.ChatId);
        builder.HasIndex(cl => cl.LinkId);
    }
}
