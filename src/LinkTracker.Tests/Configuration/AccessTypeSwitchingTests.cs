using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Configuration;
using LinkTracker.Scrapper.Extensions;
using LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;
using LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LinkTracker.Tests.Configuration;

public class AccessTypeSwitchingTests
{
    private static ServiceProvider BuildProvider(AccessType accessType)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = "Host=localhost;Database=fake;Username=test;Password=test",
                ["Database:AccessType"] = accessType.ToString(),
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDependencies(configuration);

        return services.BuildServiceProvider();
    }

    [Fact]
    public void SqlAccessType_RegistersDapperRepositories()
    {
        using var provider = BuildProvider(AccessType.Sql);

        using var scope = provider.CreateScope();

        Assert.IsType<DapperChatRepository>(scope.ServiceProvider.GetRequiredService<IChatRepository>());
        Assert.IsType<DapperLinkRepository>(scope.ServiceProvider.GetRequiredService<ILinkRepository>());
        Assert.IsType<DapperTagRepository>(scope.ServiceProvider.GetRequiredService<ITagRepository>());
    }

    [Fact]
    public void OrmAccessType_RegistersEfRepositories()
    {
        using var provider = BuildProvider(AccessType.Orm);

        using var scope = provider.CreateScope();

        Assert.IsType<EfChatRepository>(scope.ServiceProvider.GetRequiredService<IChatRepository>());
        Assert.IsType<EfLinkRepository>(scope.ServiceProvider.GetRequiredService<ILinkRepository>());
        Assert.IsType<EfTagRepository>(scope.ServiceProvider.GetRequiredService<ITagRepository>());
    }
}
