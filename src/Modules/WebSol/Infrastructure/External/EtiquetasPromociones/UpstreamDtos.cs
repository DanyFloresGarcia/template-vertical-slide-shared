using System.Text.Json.Serialization;

namespace WebSol.Infrastructure.External.EtiquetasPromociones;

internal sealed record UpstreamEnvelope<T>(
    [property: JsonPropertyName("status")] int Status,
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("message")] string? Message,
    [property: JsonPropertyName("errors")] object? Errors,
    [property: JsonPropertyName("data")] T? Data);

internal sealed record UpstreamEtiquetasData(
    [property: JsonPropertyName("idJugadorUnificado")] int IdJugadorUnificado,
    [property: JsonPropertyName("etiquetasPromociones")] IReadOnlyList<UpstreamEtiquetaItem> EtiquetasPromociones);

internal sealed record UpstreamEtiquetaItem(
    [property: JsonPropertyName("idPromocion")] int IdPromocion,
    [property: JsonPropertyName("idEjecucionSegmento")] int IdEjecucionSegmento,
    [property: JsonPropertyName("idParticipante")] long IdParticipante,
    [property: JsonPropertyName("tipoEtiqueta")] string TipoEtiqueta,
    [property: JsonPropertyName("etiqueta")] string Etiqueta,
    [property: JsonPropertyName("etiquetaHTML")] string EtiquetaHtml,
    [property: JsonPropertyName("nombrePromocion")] string? NombrePromocion);
