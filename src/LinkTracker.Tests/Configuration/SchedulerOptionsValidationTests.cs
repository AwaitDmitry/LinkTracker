using LinkTracker.Scrapper.Application.Configuration;
using LinkTracker.Scrapper.Configuration;
using LinkTracker.Scrapper.Extensions;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.Configuration;

public class SchedulerOptionsValidationTests
{
    [Fact]
    public void InvalidSchedulerOptionIntervalSeconds_ThrowException()
    {
        using var provider = BuildProvider(
            new Dictionary<string, string?>
            {
                ["Scheduler:IntervalSeconds"] = "0",
            });

        var options = provider.GetRequiredService<IOptions<SchedulerOptions>>();

        var exception = Assert.Throws<OptionsValidationException>(() => _ = options.Value);

        Assert.Contains(exception.Failures, failure => failure.Contains(nameof(SchedulerOptions.IntervalSeconds)));
    }

    [Fact]
    public void InvalidSchedulerOptionMaxDegreeOfParallelism_FailStartupValidation()
    {
        using var provider = BuildProvider(
            new Dictionary<string, string?>
            {
                ["Scheduler:MaxDegreeOfParallelism"] = "-1",
            });

        var startupValidator = provider.GetRequiredService<IStartupValidator>();

        var exception = Assert.Throws<OptionsValidationException>(startupValidator.Validate);

        Assert.Contains(
            exception.Failures,
            failure => failure.Contains(nameof(SchedulerOptions.MaxDegreeOfParallelism)));
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> overrides)
    {
        var baseConfiguration = new Dictionary<string, string?>
        {
            ["Database:ConnectionString"] = "Host=localhost;Database=fake;Username=test;Password=test",
            ["Database:AccessType"] = AccessType.Sql.ToString(),
            ["BotClient:TransportMode"] = TransportMode.Stub.ToString(),
            ["ExternalApi:GitHub:RecentUpdatesLimit"] = "10",
        };

        foreach (var pair in overrides)
        {
            baseConfiguration[pair.Key] = pair.Value;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(baseConfiguration)
            .Build();

        var services = new ServiceCollection();
        services.AddDependencies(configuration);

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
        });
    }
}
