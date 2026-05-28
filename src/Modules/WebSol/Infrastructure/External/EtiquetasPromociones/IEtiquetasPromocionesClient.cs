using WebSol.Features.GetEtiquetasInvitado;

namespace WebSol.Infrastructure.External.EtiquetasPromociones;

public interface IEtiquetasPromocionesClient
{
    Task<EtiquetasInvitadoResponse> GetEtiquetasAsync(int idJugador, CancellationToken ct = default);
}
