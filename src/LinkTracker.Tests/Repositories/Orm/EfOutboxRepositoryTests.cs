using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories.Orm;

public class EfOutboxRepositoryTests(PostgresFixture fixture) : OutboxRepositoryTestsBase(fixture)
{
    protected override IOutboxRepository CreateRepository() => new EfOutboxRepository(DbContext);

    protected override void ClearCache() => DbContext.ChangeTracker.Clear();
}
