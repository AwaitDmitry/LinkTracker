using LinkTracker.Bot.Data;
using LinkTracker.Bot.Repositories;
using LinkTracker.Bot.Repositories.Orm;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Bot.Extensions;

public static class InboxPersistenceDependencyInjection
{
    public static IServiceCollection AddInboxPersistence(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IInboxRepository, EfInboxRepository>();

        return services;
    }
}
