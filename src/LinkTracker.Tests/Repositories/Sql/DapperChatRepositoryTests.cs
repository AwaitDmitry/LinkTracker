using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories.Sql;

public class DapperChatRepositoryTests(PostgresFixture fixture) : ChatRepositoryTestsBase(fixture)
{
    protected override IChatRepository CreateRepository() => new DapperChatRepository(DataSource);
}
