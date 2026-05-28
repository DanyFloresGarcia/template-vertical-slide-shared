using WebSol.Features.GetPuntosInvitado;

namespace WebSol.Infrastructure.External.PuntosInvitado;

public interface IPuntosInvitadoClient
{
    Task<PuntosInvitadoResponse> GetPuntosAsync(int idJugador, DateOnly? startDate = null, DateOnly? endDate = null, CancellationToken ct = default);
}
