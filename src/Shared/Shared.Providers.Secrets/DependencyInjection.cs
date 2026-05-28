
using Shared.Abstractions.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Amazon.SecretsManager;
using Amazon;

namespace Shared.Providers.Secrets;
public static class DependencyInjection
{
    public static IServiceCollection AddSecretsProvider(this IServiceCollection services)
    {
        services.AddSingleton<IAmazonSecretsManager>(_ =>
        {
            var region = Environment.GetEnvironmentVariable("AWS_REGION") ?? "us-east-1";
            return new AmazonSecretsManagerClient(RegionEndpoint.GetBySystemName(region));
        });

        services.AddScoped<ISecretsService, AwsSecretsService>();

        return services;
    }
}