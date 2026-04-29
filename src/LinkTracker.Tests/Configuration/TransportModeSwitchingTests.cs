using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Services.LinkChecking;
using LinkTracker.Scrapper.BackgroundJobs;
using LinkTracker.Scrapper.Configuration;
using LinkTracker.Scrapper.Extensions;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Quartz;
using Quartz.Spi;

namespace LinkTracker.Tests.Configuration;

public class TransportModeSwitchingTests
{
    [Fact]
    public void DirectKafka_RegistersDirectStrategyAndNotificationSender()
    {
        using var provider = BuildProvider(TransportMode.DirectKafka);
        using var scope = provider.CreateScope();

        Assert.IsType<DirectLinkCheckExecutionStrategy>(
            scope.ServiceProvider.GetRequiredService<ILinkCheckExecutionStrategy>());
        Assert.IsType<AsyncNotificationSender>(
            scope.ServiceProvider.GetRequiredService<INotificationSender>());
    }

    [Fact]
    public void OutboxKafka_DontRegisterINotificationSender()
    {
        using var provider = BuildProvider(TransportMode.OutboxKafka);
        using var scope = provider.CreateScope();

        Assert.IsType<OutboxLinkCheckExecutionStrategy>(
            scope.ServiceProvider.GetRequiredService<ILinkCheckExecutionStrategy>());
        Assert.Null(scope.ServiceProvider.GetService<INotificationSender>());
    }

    private static ServiceProvider BuildProvider(TransportMode transportMode)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = "Host=localhost;Database=fake;Username=test;Password=test",
                ["Database:AccessType"] = AccessType.Sql.ToString(),
                ["BotClient:TransportMode"] = transportMode.ToString(),
                ["Messaging:Kafka:BootstrapServers"] = "localhost:9092",
                ["Messaging:Kafka:Topic"] = "link-updates",
                ["ExternalApi:GitHub:RecentUpdatesLimit"] = "10",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddDependencies(configuration);

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
        });
    }
}
