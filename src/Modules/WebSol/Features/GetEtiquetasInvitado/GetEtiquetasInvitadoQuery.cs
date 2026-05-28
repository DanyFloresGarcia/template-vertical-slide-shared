namespace WebSol.Features.GetEtiquetasInvitado;

public sealed record GetEtiquetasInvitadoQuery(int IdJugador);

public sealed record EtiquetasInvitadoResponse(
    int IdJugadorUnificado,
    IReadOnlyList<EtiquetaPromocionItem> EtiquetasPromociones);

public sealed record EtiquetaPromocionItem(
    int IdPromocion,
    int IdEjecucionSegmento,
    long IdParticipante,
    string TipoEtiqueta,
    string Etiqueta,
    string EtiquetaHtml,
    string? NombrePromocion);
