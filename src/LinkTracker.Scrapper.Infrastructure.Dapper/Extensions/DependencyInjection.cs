using Dapper;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LinkTracker.Scrapper.Infrastructure.Dapper.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddDapperInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;

        var dataSource = new NpgsqlDataSourceBuilder(connectionString).Build();

        services.AddSingleton(dataSource);
        services.AddScoped<IChatRepository, DapperChatRepository>();
        services.AddScoped<ILinkRepository, DapperLinkRepository>();
        services.AddScoped<IOutboxRepository, DapperOutboxRepository>();
        services.AddScoped<ITagRepository, DapperTagRepository>();

        return services;
    }
}
