using LinkTracker.Scrapper.Infrastructure.Migrations;
using Microsoft.Extensions.Logging.Abstractions;

var connectionString = Environment.GetEnvironmentVariable("Database__ConnectionString");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Database__ConnectionString environment variable is required.");
}

DatabaseMigrationRunner.Migrate(connectionString, NullLogger.Instance);
