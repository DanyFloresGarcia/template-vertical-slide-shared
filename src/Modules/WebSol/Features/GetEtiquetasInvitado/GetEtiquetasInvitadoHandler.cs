using Microsoft.Extensions.Logging;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using WebSol.Infrastructure.External;
using WebSol.Infrastructure.External.EtiquetasPromociones;

namespace WebSol.Features.GetEtiquetasInvitado;

public sealed class GetEtiquetasInvitadoHandler : IHandler<GetEtiquetasInvitadoQuery, Result<EtiquetasInvitadoResponse>>
{
    private readonly IEtiquetasPromocionesClient _client;
    private readonly ILogger<GetEtiquetasInvitadoHandler> _logger;

    public GetEtiquetasInvitadoHandler(IEtiquetasPromocionesClient client, ILogger<GetEtiquetasInvitadoHandler> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<Result<EtiquetasInvitadoResponse>> HandleAsync(
        GetEtiquetasInvitadoQuery request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _client.GetEtiquetasAsync(request.IdJugador, cancellationToken);
            return Result<EtiquetasInvitadoResponse>.Success(response);
        }
        catch (TaskCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            return Result<EtiquetasInvitadoResponse>.Failure(ex.Message, ErrorKind.Cancelled);
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning("Etiquetas upstream timeout — jugador {IdJugador}: {Message}", request.IdJugador, ex.Message);
            return Result<EtiquetasInvitadoResponse>.Failure(ex.Message, ErrorKind.Upstream);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Etiquetas upstream HTTP error — jugador {IdJugador}: {Message}", request.IdJugador, ex.Message);
            return Result<EtiquetasInvitadoResponse>.Failure(ex.Message, ErrorKind.Upstream);
        }
        catch (UpstreamResponseException ex)
        {
            _logger.LogWarning("Etiquetas upstream error — jugador {IdJugador}: {Message}", request.IdJugador, ex.Message);
            return Result<EtiquetasInvitadoResponse>.Failure(ex.Message, ErrorKind.Upstream);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Etiquetas unexpected error — jugador {IdJugador}", request.IdJugador);
            return Result<EtiquetasInvitadoResponse>.Failure(ex.Message, ErrorKind.Unknown);
        }
    }
}
