using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.Infrastructure.EF.Data;

public class AppDbContext : DbContext
{
    public DbSet<ChatEntity> Chats => Set<ChatEntity>();

    public DbSet<LinkEntity> Links => Set<LinkEntity>();

    public DbSet<TagEntity> Tags => Set<TagEntity>();

    public DbSet<ChatLinkEntity> ChatLinks => Set<ChatLinkEntity>();

    public DbSet<LinkTagEntity> LinkTags => Set<LinkTagEntity>();

    public DbSet<OutboxMessageEntity> OutboxMessages => Set<OutboxMessageEntity>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
