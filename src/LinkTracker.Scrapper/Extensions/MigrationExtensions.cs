using LinkTracker.Scrapper.Configuration;
using LinkTracker.Scrapper.Infrastructure.Migrations;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Extensions;

public static class MigrationExtensions
{
    public static WebApplication ApplyDbMigrations(this WebApplication app)
    {
        var dbOptions = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;

        DatabaseMigrationRunner.Migrate(
            dbOptions.ConnectionString,
            app.Logger);

        return app;
    }
}
