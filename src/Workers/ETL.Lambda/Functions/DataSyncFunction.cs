using Amazon.Lambda.Core;
using Shared.Abstractions.Interfaces;

namespace Workers.ETL.Lambda.Functions;

public class DataSyncFunction
{
    private readonly IHandler<WebSol.Features.IngestData.IngestDataCommand, Shared.Abstractions.Models.Result> _handler;

    public DataSyncFunction(IHandler<WebSol.Features.IngestData.IngestDataCommand, Shared.Abstractions.Models.Result> handler)
    {
        _handler = handler;
    }

    public async Task FunctionHandler(ILambdaContext context)
    {
        var command = new WebSol.Features.IngestData.IngestDataCommand("sample.csv", new MemoryStream());
        var result = await _handler.HandleAsync(command);
        LambdaLogger.Log($"ETL Result: {result.IsSuccess}");
    }
}