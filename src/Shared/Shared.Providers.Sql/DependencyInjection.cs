
using Shared.Abstractions.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Shared.Providers.Sql;
public static class DependencyInjection
{
    public static IServiceCollection AddSqlDatabase(this IServiceCollection services)
    {
        services.AddScoped<IDbConnectionFactory, SqlConnectionFactory>();
        return services;
    }
}