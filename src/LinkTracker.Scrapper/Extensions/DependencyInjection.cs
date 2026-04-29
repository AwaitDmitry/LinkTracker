using LinkTracker.Scrapper.Application.Abstractions.Clients;
using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Configuration;
using LinkTracker.Scrapper.Application.Policies;
using LinkTracker.Scrapper.Application.Services.LinkChecking;
using LinkTracker.Scrapper.Application.Services.OutBoxDispatching;
using LinkTracker.Scrapper.Application.Services.UseCases;
using LinkTracker.Scrapper.BackgroundJobs;
using LinkTracker.Scrapper.BackgroundServices;
using LinkTracker.Scrapper.Configuration;
using LinkTracker.Scrapper.Infrastructure.Dapper.Extensions;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Handlers;
using LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Interceptors;
using LinkTracker.Scrapper.Infrastructure.EF.Extensions;
using LinkTracker.Scrapper.Infrastructure.ExternalSources;
using LinkTracker.Scrapper.Infrastructure.ExternalSources.Configuration;
using LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.Extensions;
using LinkTracker.Shared.Protos.Bot;
using Quartz;

namespace LinkTracker.Scrapper.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddDependencies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<BotClientOptions>(
            configuration.GetSection(BotClientOptions.SectionName));
        services.AddOptions<SchedulerOptions>()
            .Bind(configuration.GetSection(SchedulerOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<OutboxDispatcherOptions>()
            .Bind(configuration.GetSection(OutboxDispatcherOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => options.MaxRetryDelaySeconds >= options.BaseRetryDelaySeconds,
                "OutboxDispatcherOptions: MaxRetryDelaySeconds must be >= BaseRetryDelaySeconds.")
            .ValidateOnStart();
        services.AddOptions<ExternalApiSettings>()
            .Bind(configuration.GetSection(ExternalApiSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.Configure<DatabaseOptions>(
            configuration.GetSection(DatabaseOptions.SectionName));

        var dbOptions = configuration
            .GetSection(DatabaseOptions.SectionName)
            .Get<DatabaseOptions>()
            ?? throw new InvalidOperationException("Database configuration is required. Set Database__ConnectionString.");

        switch (dbOptions.AccessType)
        {
            case AccessType.Sql:
                services.AddDapperInfrastructure(dbOptions.ConnectionString);
                break;

            case AccessType.Orm:
                services.AddEfInfrastructure(dbOptions.ConnectionString);
                break;
        }

        services.AddScoped<ILinkService, LinkService>();
        services.AddScoped<ILinkScanService, LinkScanService>();
        services.AddScoped<ILinkCheckCompletionService, LinkCheckCompletionService>();
        services.AddScoped<IOutboxMessageFactory, OutboxMessageFactory>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IOutboxRetryPolicy, ExponentialOutboxRetryPolicy>();
        services.AddScoped<IOutboxDispatchProcessor, OutboxDispatchProcessor>();

        services.AddHttpClient<GitHubLinkChecker>(client =>
        {
            client.BaseAddress = new Uri("https://api.github.com");
        });
        services.AddHttpClient<StackOverflowLinkChecker>(client =>
        {
            client.BaseAddress = new Uri("https://api.stackexchange.com");
        });
        services.AddSingleton<ILinkChecker>(sp => sp.GetRequiredService<GitHubLinkChecker>());
        services.AddSingleton<ILinkChecker>(sp => sp.GetRequiredService<StackOverflowLinkChecker>());

        services.AddTransient<SecretTokenDelegatingHandler>();

        var botClientOptions = configuration
            .GetSection(BotClientOptions.SectionName)
            .Get<BotClientOptions>() ?? new BotClientOptions();

        switch (botClientOptions.TransportMode)
        {
            case TransportMode.Http:
                services.AddHttpClient<IBotClient, HttpBotClient>(client =>
                    {
                        client.BaseAddress = new Uri(botClientOptions.BaseUrl);
                    })
                    .AddHttpMessageHandler<SecretTokenDelegatingHandler>()
                    .AddStandardResilienceHandler();

                services.AddScoped<INotificationSender, SyncNotificationSender>();
                services.AddScoped<ILinkCheckExecutionStrategy, DirectLinkCheckExecutionStrategy>();
                break;

            case TransportMode.Grpc:
                services.AddSingleton<SecretTokenClientInterceptor>();

                services.AddGrpcClient<BotUpdatesService.BotUpdatesServiceClient>(o =>
                    {
                        o.Address = new Uri(botClientOptions.BaseUrl);
                    })
                    .AddInterceptor<SecretTokenClientInterceptor>();

                services.AddSingleton<IBotClient, GrpcBotClient>();

                services.AddScoped<INotificationSender, SyncNotificationSender>();
                services.AddScoped<ILinkCheckExecutionStrategy, DirectLinkCheckExecutionStrategy>();
                break;

            case TransportMode.DirectKafka:
                services.AddKafkaMessaging(configuration);
                services.AddScoped<INotificationSender, AsyncNotificationSender>();
                services.AddScoped<ILinkCheckExecutionStrategy, DirectLinkCheckExecutionStrategy>();
                break;

            case TransportMode.OutboxKafka:
                services.AddKafkaMessaging(configuration);
                services.AddHostedService<OutboxDispatchBackgroundService>();
                services.AddScoped<ILinkCheckExecutionStrategy, OutboxLinkCheckExecutionStrategy>();
                break;

            default:
                services.AddSingleton<IBotClient, StubBotClient>();
                services.AddScoped<INotificationSender, SyncNotificationSender>();
                services.AddScoped<ILinkCheckExecutionStrategy, DirectLinkCheckExecutionStrategy>();
                break;
        }

        var schedulerOptions = configuration
            .GetSection(SchedulerOptions.SectionName)
            .Get<SchedulerOptions>() ?? new SchedulerOptions();

        services.AddQuartz(q =>
        {
            var jobKey = new JobKey("link-check-job");
            q.AddJob<LinkCheckJob>(opts => opts.WithIdentity(jobKey));
            q.AddTrigger(opts => opts
                .ForJob(jobKey)
                .WithSimpleSchedule(x => x
                    .WithIntervalInSeconds(schedulerOptions.IntervalSeconds)
                    .RepeatForever()));
        });
        services.AddQuartzHostedService(q => q.WaitForJobsToComplete = true);

        services.AddControllers();
        services.AddGrpc(options =>
        {
            options.Interceptors.Add<SecretTokenServerInterceptor>();
        });
        services.AddGrpcReflection();

        return services;
    }
}
