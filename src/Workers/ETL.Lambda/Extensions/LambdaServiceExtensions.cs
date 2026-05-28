using Microsoft.Extensions.DependencyInjection;

namespace Workers.ETL.Lambda.Extensions;

public static class LambdaServiceExtensions
{
    public static IServiceCollection AddLambdaServices(this IServiceCollection services)
    {
        services.AddScoped<Functions.DataSyncFunction>();
        return services;
    }
}