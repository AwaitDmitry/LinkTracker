using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Infrastructure.Migrations;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Extensions;

public static class MigrationExtensions
{
    public static WebApplication ApplyDbMigrations(this WebApplication app)
    {
        var dbOptions = app.Services.GetRequiredService<IOptions<BotServiceDatabaseOptions>>().Value;

        DatabaseMigrationRunner.Migrate(
            dbOptions.ConnectionString,
            dbOptions.Schema,
            app.Logger);

        return app;
    }
}
