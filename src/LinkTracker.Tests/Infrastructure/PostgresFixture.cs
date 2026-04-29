using Dapper;
using LinkTracker.Scrapper.Infrastructure.Migrations;
using Testcontainers.PostgreSql;

namespace LinkTracker.Tests.Infrastructure;

public class PostgresFixture : IAsyncLifetime
{
    static PostgresFixture()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("linktracker_test")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        RunMigrations();
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    private void RunMigrations()
    {
        DatabaseMigrationRunner.Migrate(ConnectionString);
    }
}
