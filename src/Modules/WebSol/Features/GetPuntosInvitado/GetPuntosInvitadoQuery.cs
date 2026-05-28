namespace WebSol.Features.GetPuntosInvitado;

public sealed record GetPuntosInvitadoQuery(int IdJugador, DateOnly? StartDate = null, DateOnly? EndDate = null);

public sealed record PuntosInvitadoResponse(
    int IdJugador,
    decimal TotalPuntos,
    IReadOnlyList<DetallePuntoItem> DetallesPuntos);

public sealed record DetallePuntoItem(
    string? Fecha,
    decimal? TotalPuntos);
