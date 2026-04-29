using System.Reflection;
using EvolveDb;
using EvolveDb.Dialect;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkTracker.Scrapper.Infrastructure.Migrations;

public static class DatabaseMigrationRunner
{
    private const string ForwardMigrationsFilter =
        "LinkTracker.Scrapper.Infrastructure.Migrations.Migrations.Forward.";

    public static void Migrate(
        string connectionString,
        ILogger? logger = null,
        int maxRetries = 10,
        int startDelayMs = 2000)
    {

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));
        }

        var delay = startDelayMs;

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                logger?.LogInformation(
                    "Attempting to migrate database. Attempt: {Attempt} / {MaxRetries}.",
                    attempt,
                    maxRetries);

                using var connection = new NpgsqlConnection(connectionString);

                var evolve = new Evolve(
                    connection,
                    message => logger?.LogInformation("{Message}", message),
                    DBMS.PostgreSQL);

                evolve.EmbeddedResourceAssemblies = [Assembly.GetExecutingAssembly()];
                evolve.EmbeddedResourceFilters = [ForwardMigrationsFilter];
                evolve.IsEraseDisabled = true;

                evolve.Migrate();

                logger?.LogInformation("Migrated database. Attempt {Attempt}.", attempt);
                return;
            }
            catch (Exception ex) when (attempt < maxRetries && IsDbError(ex))
            {
                logger?.LogWarning(
                    ex,
                    "Migration failed due to transient database error on attempt {Attempt}. Retrying.",
                    attempt);

                Thread.Sleep(delay);
                delay = Math.Min(delay * 2, 30000);
            }
            catch (Exception ex)
            {
                logger?.LogCritical(ex, "Database migration failed.");
                throw;
            }
        }
    }

    private static bool IsDbError(Exception? ex)
    {
        while (ex != null)
        {
            if (ex is NpgsqlException npgsqlEx && npgsqlEx.IsTransient)
            {
                return true;
            }

            ex = ex.InnerException;
        }

        return false;
    }
}
