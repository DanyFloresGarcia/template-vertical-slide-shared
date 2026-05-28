using Microsoft.Extensions.DependencyInjection;
using Shared.Abstractions.Interfaces;

namespace Shared.Providers.Firestore;

public static class DependencyInjection
{
    public static IServiceCollection AddFirestore(this IServiceCollection services)
    {
        services.AddScoped<IFirestoreDbFactory, FirestoreDbFactory>();
        return services;
    }
}