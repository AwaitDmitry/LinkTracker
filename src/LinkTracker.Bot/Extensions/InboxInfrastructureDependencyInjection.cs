using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.BackgroundServices;
using LinkTracker.Bot.Infrastructure.Messaging.Kafka.Consumers;
using LinkTracker.Bot.Infrastructure.Messaging.Kafka.Publishers;
using LinkTracker.Bot.Inbox;
using LinkTracker.Bot.Inbox.Policies;
using LinkTracker.Bot.Inbox.Services;

namespace LinkTracker.Bot.Extensions;

public static class InboxInfrastructureDependencyInjection
{
    public static IServiceCollection AddInboxInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<BotServiceDatabaseOptions>()
            .Bind(configuration.GetSection(BotServiceDatabaseOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<KafkaConsumerOptions>()
            .Bind(configuration.GetSection(KafkaConsumerOptions.SectionName));

        services.AddOptions<KafkaDlqOptions>()
            .Bind(configuration.GetSection(KafkaDlqOptions.SectionName));

        services.AddOptions<InboxDispatcherOptions>()
            .Bind(configuration.GetSection(InboxDispatcherOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => options.MaxRetryDelaySeconds >= options.BaseRetryDelaySeconds,
                "InboxDispatcherOptions: MaxRetryDelaySeconds must be >= BaseRetryDelaySeconds.")
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IDlqPublisher, KafkaDlqPublisher>();
        services.AddSingleton<IKafkaInboxConsumer, KafkaInboxConsumer>();
        services.AddScoped<IInboxRetryPolicy, ExponentialInboxRetryPolicy>();
        services.AddScoped<IInboxDispatchProcessor, InboxDispatchProcessor>();
        services.AddHostedService<KafkaConsumerBackgroundService>();
        services.AddHostedService<InboxDispatchBackgroundService>();

        return services;
    }
}
