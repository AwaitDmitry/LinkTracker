using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories.Sql;

public class DapperOutboxRepositoryTests(PostgresFixture fixture) : OutboxRepositoryTestsBase(fixture)
{
    protected override IOutboxRepository CreateRepository() => new DapperOutboxRepository(DataSource);
}
