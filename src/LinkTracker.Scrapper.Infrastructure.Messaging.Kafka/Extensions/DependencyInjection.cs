using Confluent.Kafka;
using LinkTracker.Scrapper.Application.Abstractions.Messaging;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Configuration;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Publishers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddKafkaMessaging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<KafkaProducerOptions>()
            .Bind(configuration.GetSection(KafkaProducerOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IProducer<string, string>>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<KafkaProducerOptions>>().Value;
            var kafkaProducerConfig = ProducerConfigMapper.FromOptions(options);

            return new ProducerBuilder<string, string>(kafkaProducerConfig).Build();
        });

        services.AddSingleton<ILinkUpdatePublisher, KafkaLinkUpdatePublisher>();

        return services;
    }
}
