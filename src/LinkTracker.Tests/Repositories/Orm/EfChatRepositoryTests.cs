using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories.Orm;

public class EfChatRepositoryTests(PostgresFixture fixture) : ChatRepositoryTestsBase(fixture)
{
    protected override IChatRepository CreateRepository() => new EfChatRepository(DbContext);
}
