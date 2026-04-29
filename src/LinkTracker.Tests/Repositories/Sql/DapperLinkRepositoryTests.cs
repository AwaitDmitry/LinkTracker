using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories.Sql;

public class DapperLinkRepositoryTests(PostgresFixture fixture) : LinkRepositoryTestsBase(fixture)
{
    protected override IChatRepository CreateChatRepo() => new DapperChatRepository(DataSource);
    protected override ILinkRepository CreateLinkRepo() => new DapperLinkRepository(DataSource);
    protected override ITagRepository CreateTagRepo() => new DapperTagRepository(DataSource);
}
