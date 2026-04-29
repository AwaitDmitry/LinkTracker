using Dapper;
using LinkTracker.Scrapper.Infrastructure.EF.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LinkTracker.Tests.Infrastructure;

[Collection("Postgres")]
[Trait("Category", "Integration")]
public abstract class DatabaseTestBase : IAsyncLifetime
{
    protected readonly PostgresFixture Fixture;
    protected NpgsqlDataSource DataSource = null!;
    protected AppDbContext DbContext = null!;

    protected DatabaseTestBase(PostgresFixture fixture)
    {
        Fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        DataSource = NpgsqlDataSource.Create(Fixture.ConnectionString);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(DataSource)
            .Options;
        DbContext = new AppDbContext(options);

        await using var connection = await DataSource.OpenConnectionAsync();
        await connection.ExecuteAsync(
            "TRUNCATE chats, links, tags, chat_link, link_tag, outbox_messages CASCADE");
    }

    public async Task DisposeAsync()
    {
        await DbContext.DisposeAsync();
        await DataSource.DisposeAsync();
    }
}
