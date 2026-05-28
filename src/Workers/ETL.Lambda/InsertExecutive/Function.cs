using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;


// Shared
using Shared.Abstractions.Interfaces;
using Shared.Providers.Secrets;
using Shared.Providers.Sql;
using Shared.Providers.Firestore;

// Modules
using WebSol;
using WebSol.Features.IngestData;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace Workers.ETL.Lambda.InsertExecutive;

public class Function
{
    private readonly IServiceProvider _serviceProvider;
    public Function()
    {
        var builder = Host.CreateApplicationBuilder();

        // Providers (infra encapsulada)
        builder.Services.AddSecretsProvider();
        builder.Services.AddSqlDatabase();
        builder.Services.AddFirestore();

        // Modules (incluye handlers)
        builder.Services.AddWebSolModule(builder.Configuration, isWorker: true);

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();

        _serviceProvider = builder.Build().Services;
    }
    public async Task FunctionHandler(SQSEvent evnt, ILambdaContext context)
    {
        using var scope = _serviceProvider.CreateScope();

        var handler = scope.ServiceProvider.GetRequiredService<IngestDataHandler>();

        try
        {
            foreach (var message in evnt.Records)
            {
                LambdaLogger.Log($"Mensaje: {message.Body}");

                var command = new IngestDataCommand(message.Body);

                var result = await handler.HandleAsync(command);

                LambdaLogger.Log($"Resultado: {result.IsSuccess}");

                if (!result.IsSuccess)
                    throw new Exception(result.Error);
            }
        }
        catch (Exception ex)
        {
            LambdaLogger.Log($"Error: {ex.Message}");
            throw;
        }
    }

}