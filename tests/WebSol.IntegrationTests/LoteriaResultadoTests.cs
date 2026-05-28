using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class LoteriaResultadoTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly ApiWebApplicationFactory _factory;

    public LoteriaResultadoTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    // ── CT-LR-07: envelope has data, success, message ──
    [Fact]
    public async Task GetLoteriaResultado_EnvelopeHasRequiredKeys()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/resultado");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        HasProperty(json, "data").Should().BeTrue("envelope must contain 'data'");
        HasProperty(json, "success").Should().BeTrue("envelope must contain 'success'");
        HasProperty(json, "message").Should().BeTrue("envelope must contain 'message'");
    }

    // ── CT-LR-01: 200, success=true, data is array ──
    [Fact]
    public async Task GetLoteriaResultado_Returns200WithSuccessAndDataArray()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/resultado");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        json.GetProperty("success").GetBoolean().Should().BeTrue();
        json.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Array);
    }

    // ── CT-LR-02: Posicion deserialized as long ──
    [Fact]
    public async Task GetLoteriaResultado_ItemPosicion_IsDeserializableAsLong()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/resultado");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        var data = json.GetProperty("data");
        if (data.GetArrayLength() == 0)
            return;

        foreach (var item in data.EnumerateArray())
        {
            var act = () => item.GetProperty("posicion").GetInt64();
            act.Should().NotThrow("Posicion must deserialize as long (bigint from SP)");
        }
    }

    // ── CT-LR-09: FechaSorteo matches dd-MM-yyyy when non-empty ──
    [Fact]
    public async Task GetLoteriaResultado_FechaSorteo_MatchesExpectedFormat()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/resultado");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        var data = json.GetProperty("data");
        var dateRegex = new Regex(@"^\d{2}-\d{2}-\d{4}$");

        foreach (var item in data.EnumerateArray())
        {
            var fecha = item.GetProperty("fechaSorteo").GetString() ?? string.Empty;
            if (string.IsNullOrEmpty(fecha))
                continue;

            dateRegex.IsMatch(fecha).Should().BeTrue(
                $"FechaSorteo '{fecha}' must match dd-MM-yyyy format");
        }
    }

    // ── CT-LR-10: loteria resultado and sorteo resultado return DIFFERENT data ──
    [Fact]
    public async Task GetLoteriaResultado_ReturnsDataDifferentFromSorteoResultado()
    {
        var sorteoResponse = await _client.GetAsync("/api/reportes/sorteo/resultado");
        var loteriaResponse = await _client.GetAsync("/api/reportes/loteria/resultado");

        sorteoResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        loteriaResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var sorteoJson = await ParseJsonAsync(sorteoResponse);
        var loteriaJson = await ParseJsonAsync(loteriaResponse);

        var sorteoCount = sorteoJson.GetProperty("data").GetArrayLength();
        var loteriaCount = loteriaJson.GetProperty("data").GetArrayLength();

        sorteoCount.Should().NotBe(loteriaCount,
            "sorteo resultado (IdPromocion=41) and loteria resultado (IdPromocion=42,43) query different promotions");
    }

    private static async Task<JsonElement> ParseJsonAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body).RootElement;
    }

    private static bool HasProperty(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out _);
}
