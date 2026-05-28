using System.Text.Json.Serialization;

namespace WebSol.Infrastructure.External.PuntosInvitado;

internal sealed record UpstreamPuntosEnvelope(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("error")] string? Error,
    [property: JsonPropertyName("data")] UpstreamPuntosData? Data);

internal sealed record UpstreamPuntosData(
    [property: JsonPropertyName("playerId")] string? PlayerId,
    [property: JsonPropertyName("totalPoints")] decimal TotalPoints,
    [property: JsonPropertyName("detailsPoints")] IReadOnlyList<UpstreamDetallePuntoItem>? DetailsPoints);

internal sealed record UpstreamDetallePuntoItem(
    [property: JsonPropertyName("totalPoints")] decimal? TotalPoints,
    [property: JsonPropertyName("date")] string? Date);
