using System.Reflection;
using EvolveDb;
using EvolveDb.Dialect;
using Npgsql;

namespace LinkTracker.Bot.Infrastructure.Migrations;

public static class DatabaseMigrationRunner
{
    private const string ForwardMigrationsFilter =
        "LinkTracker.Bot.Migrations.Forward.";

    private const string MetadataTableName = "schema_history";

    public static void Migrate(
        string connectionString,
        string schema,
        ILogger? logger = null,
        int maxRetries = 10,
        int startDelayMs = 2000)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Connection string cannot be null or empty", nameof(connectionString));
        }

        if (string.IsNullOrWhiteSpace(schema))
        {
            throw new ArgumentException("Schema cannot be null or empty", nameof(schema));
        }

        var delay = startDelayMs;

        for (var attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                logger?.LogInformation(
                    "Attempting to migrate bot database. Attempt: {Attempt} / {MaxRetries}. Schema: {Schema}",
                    attempt,
                    maxRetries,
                    schema);

                using var connection = new NpgsqlConnection(connectionString);
                var evolve = new Evolve(
                    connection,
                    message => logger?.LogInformation("{Message}", message),
                    DBMS.PostgreSQL);

                evolve.EmbeddedResourceAssemblies = [Assembly.GetExecutingAssembly()];
                evolve.EmbeddedResourceFilters = [ForwardMigrationsFilter];
                evolve.MetadataTableName = MetadataTableName;
                evolve.MetadataTableSchema = schema;
                evolve.Schemas = [schema];
                evolve.Placeholders["${schema}"] = schema;
                evolve.IsEraseDisabled = true;

                evolve.Migrate();

                logger?.LogInformation(
                    "Bot database migrated successfully. Attempt: {Attempt}. Schema: {Schema}",
                    attempt,
                    schema);
                return;
            }
            catch (Exception ex) when (attempt < maxRetries && IsDbError(ex))
            {
                logger?.LogWarning(
                    ex,
                    "Bot database migration failed due to transient database error on attempt {Attempt}. Retrying.",
                    attempt);

                Thread.Sleep(delay);
                delay = Math.Min(delay * 2, 30000);
            }
            catch (Exception ex)
            {
                logger?.LogCritical(ex, "Bot database migration failed.");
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
