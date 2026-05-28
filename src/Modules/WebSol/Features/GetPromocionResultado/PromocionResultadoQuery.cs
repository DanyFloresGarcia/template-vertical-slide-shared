namespace WebSol.Features.GetPromocionResultado;

public record PromocionResultadoQuery(
    string IdPromocion,
    string IdSegmento,
    int? IdDetalle = null,
    string? Tarjeta = null,
    string? Nombres = null,
    int? Ejecutivo = null);
