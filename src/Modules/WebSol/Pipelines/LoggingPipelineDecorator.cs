using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;

namespace WebSol.Pipelines;

public class LoggingPipelineDecorator<TRequest, TResponse> : IHandler<TRequest, TResponse>
{
    private readonly IHandler<TRequest, TResponse> _innerHandler;
    private readonly ILogger<LoggingPipelineDecorator<TRequest, TResponse>> _logger;

    public LoggingPipelineDecorator(
        IHandler<TRequest, TResponse> innerHandler,
        ILogger<LoggingPipelineDecorator<TRequest, TResponse>> logger)
    {
        _innerHandler = innerHandler;
        _logger = logger;
    }

    public async Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken = default)
    {
        var handler = typeof(TRequest).Name;
        var sw = Stopwatch.StartNew();

        var result = await _innerHandler.HandleAsync(request, cancellationToken);

        sw.Stop();

        if (result is IResultInfo ri)
        {
            if (ri.IsSuccess)
                _logger.LogInformation("{Handler} OK — {ElapsedMs}ms", handler, sw.ElapsedMilliseconds);
            else if (ri.ErrorKind == ErrorKind.Upstream)
                _logger.LogWarning("{Handler} FAIL upstream — {Error} — {ElapsedMs}ms", handler, ri.Error, sw.ElapsedMilliseconds);
            else if (ri.ErrorKind == ErrorKind.Cancelled)
                _logger.LogInformation("{Handler} cancelled — {ElapsedMs}ms", handler, sw.ElapsedMilliseconds);
            else
                _logger.LogError("{Handler} FAIL {ErrorKind} — {Error} — {ElapsedMs}ms", handler, ri.ErrorKind, ri.Error, sw.ElapsedMilliseconds);
        }
        else
        {
            _logger.LogInformation("{Handler} completed — {ElapsedMs}ms", handler, sw.ElapsedMilliseconds);
        }

        return result;
    }
}
