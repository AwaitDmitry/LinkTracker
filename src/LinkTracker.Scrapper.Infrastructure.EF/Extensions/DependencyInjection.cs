using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.EF.Data;
using LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinkTracker.Scrapper.Infrastructure.EF.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddEfInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IChatRepository, EfChatRepository>();
        services.AddScoped<ILinkRepository, EfLinkRepository>();
        services.AddScoped<IOutboxRepository, EfOutboxRepository>();
        services.AddScoped<ITagRepository, EfTagRepository>();

        return services;
    }
}
