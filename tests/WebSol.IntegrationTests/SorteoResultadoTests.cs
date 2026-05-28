using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class SorteoResultadoTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly HttpClient _client;

    public SorteoResultadoTests(ApiWebApplicationFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    // ── CT-SR-07: envelope has data, success, message ──
    [Fact]
    public async Task GetSorteoResultado_EnvelopeHasRequiredKeys()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/resultado");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        HasProperty(json, "data").Should().BeTrue("envelope must contain 'data'");
        HasProperty(json, "success").Should().BeTrue("envelope must contain 'success'");
        HasProperty(json, "message").Should().BeTrue("envelope must contain 'message'");
    }

    // ── CT-SR-01: 200, success=true, data is array ──
    [Fact]
    public async Task GetSorteoResultado_Returns200WithSuccessAndDataArray()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/resultado");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        json.GetProperty("success").GetBoolean().Should().BeTrue();
        json.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Array);
    }

    // ── CT-SR-02: Posicion deserialized as long ──
    [Fact]
    public async Task GetSorteoResultado_ItemPosicion_IsDeserializableAsLong()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/resultado");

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

    // ── CT-SR-09: FechaSorteo matches dd-MM-yyyy when non-empty ──
    [Fact]
    public async Task GetSorteoResultado_FechaSorteo_MatchesExpectedFormat()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/resultado");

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

    private static async Task<JsonElement> ParseJsonAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body).RootElement;
    }

    private static bool HasProperty(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out _);
}
