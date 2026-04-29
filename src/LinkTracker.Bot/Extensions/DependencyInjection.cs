using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Handlers;
using LinkTracker.Bot.Interceptors;
using LinkTracker.Bot.Services;
using LinkTracker.Bot.StateMachine;
using LinkTracker.Bot.StateHandlers;
using LinkTracker.Shared.Protos.Scrapper;


namespace LinkTracker.Bot.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddDependencies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<BotOptions>(
            configuration.GetSection(BotOptions.SectionName));

        services.Configure<ScrapperClientOptions>(
            configuration.GetSection(ScrapperClientOptions.SectionName));

        services.AddInboxInfrastructure(configuration);

        var databaseOptions = configuration
            .GetSection(BotServiceDatabaseOptions.SectionName)
            .Get<BotServiceDatabaseOptions>() ?? new BotServiceDatabaseOptions();

        services.AddInboxPersistence(databaseOptions.ConnectionString);

        services.AddTelegramBotClient();

        services.AddSingleton<IStateRepository, InMemoryStateRepository>();

        services.AddSingleton<IBotCommand, StartCommand>();
        services.AddSingleton<IBotCommand, HelpCommand>();
        services.AddSingleton<IBotCommand, TrackCommand>();
        services.AddSingleton<IBotCommand, UntrackCommand>();
        services.AddSingleton<IBotCommand, ListCommand>();
        services.AddSingleton<IBotCommand, CancelCommand>();

        services.AddSingleton<IStateHandler, WaitingForLinkHandler>();
        services.AddSingleton<IStateHandler, WaitingForTagsHandler>();

        services.AddSingleton<IBotCommandRegistry, BotCommandRegistry>();
        services.AddSingleton<Lazy<IBotCommandRegistry>>(sp =>
            new Lazy<IBotCommandRegistry>(() => sp.GetRequiredService<IBotCommandRegistry>()));

        services.AddSingleton<CommandDispatcher>();
        services.AddHostedService<BotUpdateHandler>();

        services.AddTransient<SecretTokenDelegatingHandler>();

        var scrapperOptions = configuration
            .GetSection(ScrapperClientOptions.SectionName)
            .Get<ScrapperClientOptions>() ?? new ScrapperClientOptions();

        switch (scrapperOptions.TransportMode)
        {
            case TransportMode.Http:
                services.AddHttpClient<IScrapperClient, HttpScrapperClient>(client =>
                    {
                        client.BaseAddress = new Uri(scrapperOptions.BaseUrl);
                    })
                    .AddHttpMessageHandler<SecretTokenDelegatingHandler>()
                    .AddStandardResilienceHandler();
                break;

            case TransportMode.Grpc:
                services.AddSingleton<SecretTokenClientInterceptor>();

                services.AddGrpcClient<ScrapperService.ScrapperServiceClient>(o =>
                    {
                        o.Address = new Uri(scrapperOptions.BaseUrl);
                    })
                    .AddInterceptor<SecretTokenClientInterceptor>();

                services.AddSingleton<IScrapperClient, GrpcScrapperClient>();
                break;

            case TransportMode.Stub:
            default:
                services.AddSingleton<IScrapperClient, StubScrapperClient>();
                break;
        }

        services.AddSingleton<IBotUpdateService, BotUpdateService>();

        return services;
    }
}
