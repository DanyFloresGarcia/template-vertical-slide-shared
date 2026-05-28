using Microsoft.Extensions.DependencyInjection;

namespace CRMAtlanticCloud;

public static class DependencyInjection
{
    public static IServiceCollection AddCRMAtlanticCloudModule(this IServiceCollection services)
    {
        services.AddScoped<Infrastructure.Repositories.CustomerRepository>();
        return services;
    }
}