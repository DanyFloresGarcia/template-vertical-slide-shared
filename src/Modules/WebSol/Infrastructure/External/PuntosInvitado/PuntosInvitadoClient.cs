using Polly.Timeout;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WebSol.Features.GetPuntosInvitado;

namespace WebSol.Infrastructure.External.PuntosInvitado;

public sealed class PuntosInvitadoClient : IPuntosInvitadoClient
{
    private const string ApiKeyHeaderName = "x-api-key";

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _apiKey;

    public PuntosInvitadoClient(HttpClient http, IOptions<PuntosInvitadoOptions> options)
    {
        _http = http;
        _baseUrl = options.Value.BaseUrl.TrimEnd('/');
        _apiKey = options.Value.ApiKey;
    }

    public async Task<PuntosInvitadoResponse> GetPuntosAsync(int idJugador, DateOnly? startDate = null, DateOnly? endDate = null, CancellationToken ct = default)
    {
        var url = $"{_baseUrl}/points?playerId={idJugador}";
        if (startDate.HasValue) url += $"&startDate={startDate.Value:yyyy-MM-dd}";
        if (endDate.HasValue)   url += $"&endDate={endDate.Value:yyyy-MM-dd}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(ApiKeyHeaderName, _apiKey);

        HttpResponseMessage rawResponse;
        try
        {
            rawResponse = await _http.SendAsync(request, ct);
        }
        catch (TimeoutRejectedException ex)
        {
            throw new UpstreamResponseException($"Upstream timeout: {ex.Message}");
        }
        using var response = rawResponse;
        response.EnsureSuccessStatusCode();

        UpstreamPuntosEnvelope? envelope;
        try
        {
            envelope = await response.Content
                .ReadFromJsonAsync<UpstreamPuntosEnvelope>(ct);
        }
        catch (JsonException ex)
        {
            throw new UpstreamResponseException($"Upstream returned unparseable JSON: {ex.Message}");
        }

        if (envelope is null || !envelope.Success || envelope.Data is null)
            throw new UpstreamResponseException("Upstream returned an unsuccessful response.");

        var data = envelope.Data;
        var items = (data.DetailsPoints ?? [])
            .Select(i => new DetallePuntoItem(i.Date, i.TotalPoints))
            .ToList();

        return new PuntosInvitadoResponse(idJugador, data.TotalPoints, items);
    }
}
