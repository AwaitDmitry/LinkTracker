using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories.Orm;

public class EfLinkRepositoryTests(PostgresFixture fixture) : LinkRepositoryTestsBase(fixture)
{
    protected override IChatRepository CreateChatRepo() => new EfChatRepository(DbContext);
    protected override ILinkRepository CreateLinkRepo() => new EfLinkRepository(DbContext);
    protected override ITagRepository CreateTagRepo() => new EfTagRepository(DbContext);
    protected override void ClearCache() => DbContext.ChangeTracker.Clear();
}
