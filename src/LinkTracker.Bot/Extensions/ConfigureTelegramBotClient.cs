using LinkTracker.Bot.Configuration;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace LinkTracker.Bot.Extensions;

public static class ConfigureTelegramBotClient
{
    public static IServiceCollection AddTelegramBotClient(
        this IServiceCollection services)
    {
        services.AddSingleton<ITelegramBotClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<BotOptions>>().Value;

            if (string.IsNullOrWhiteSpace(options.Token))
            {
                throw new InvalidOperationException("Telegram Bot Token не задан!");
            }

            return new TelegramBotClient(options.Token);
        });

        return services;
    }
}