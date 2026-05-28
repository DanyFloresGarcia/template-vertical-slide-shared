using Polly.Timeout;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WebSol.Features.GetEtiquetasInvitado;

namespace WebSol.Infrastructure.External.EtiquetasPromociones;

public sealed class EtiquetasPromocionesClient : IEtiquetasPromocionesClient
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _apiKey;

    public EtiquetasPromocionesClient(HttpClient http, IOptions<EtiquetasPromocionesOptions> options)
    {
        _http = http;
        _baseUrl = options.Value.BaseUrl.TrimEnd('/');
        _apiKey = options.Value.ApiKey;
    }

    public async Task<EtiquetasInvitadoResponse> GetEtiquetasAsync(int idJugador, CancellationToken ct = default)
    {
        var url = $"{_baseUrl}/api/v1/invitados/{idJugador}/etiquetas";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("x-api-key", _apiKey);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (TimeoutRejectedException ex)
        {
            throw new UpstreamResponseException($"Upstream timeout: {ex.Message}");
        }
        response.EnsureSuccessStatusCode();

        UpstreamEnvelope<UpstreamEtiquetasData>? envelope;
        try
        {
            envelope = await response.Content
                .ReadFromJsonAsync<UpstreamEnvelope<UpstreamEtiquetasData>>(ct);
        }
        catch (JsonException ex)
        {
            throw new UpstreamResponseException($"Upstream returned unparseable JSON: {ex.Message}");
        }

        if (envelope is null || !envelope.Success || envelope.Data is null)
            throw new UpstreamResponseException("Upstream returned an unsuccessful response.");

        var data = envelope.Data;
        var items = data.EtiquetasPromociones
            .Select(i => new EtiquetaPromocionItem(
                i.IdPromocion,
                i.IdEjecucionSegmento,
                i.IdParticipante,
                i.TipoEtiqueta,
                i.Etiqueta,
                i.EtiquetaHtml,
                i.NombrePromocion))
            .ToList();

        return new EtiquetasInvitadoResponse(data.IdJugadorUnificado, items);
    }
}
