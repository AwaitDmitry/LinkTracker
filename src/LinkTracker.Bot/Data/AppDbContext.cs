using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Data;

public class AppDbContext : DbContext
{
    private readonly string _schema;

    public DbSet<InboxMessageEntity> InboxMessages => Set<InboxMessageEntity>();

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        IOptions<BotServiceDatabaseOptions> databaseOptions) : base(options)
    {
        var configuredSchema = databaseOptions.Value.Schema;
        _schema = string.IsNullOrWhiteSpace(configuredSchema)
            ? "bot"
            : configuredSchema;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
