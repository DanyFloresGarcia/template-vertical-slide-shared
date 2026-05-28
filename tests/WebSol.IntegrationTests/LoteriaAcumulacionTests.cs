using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class LoteriaAcumulacionTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly HttpClient _client;

    public LoteriaAcumulacionTests(ApiWebApplicationFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    // ── CT-LA-06: missing idDetalle → 400 with "error" key ──
    [Fact]
    public async Task GetLoteriaAcumulacion_WithoutIdDetalle_Returns400WithErrorKey()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/acumulacion");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var json = await ParseJsonAsync(response);
        HasProperty(json, "error").Should().BeTrue("body must contain 'error' key on 400");
    }

    // ── CT-LA-08: valid request → envelope has data, success, message ──
    [Fact]
    public async Task GetLoteriaAcumulacion_ValidRequest_EnvelopeHasRequiredKeys()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/acumulacion?idDetalle=1153");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        HasProperty(json, "data").Should().BeTrue("envelope must contain 'data'");
        HasProperty(json, "success").Should().BeTrue("envelope must contain 'success'");
        HasProperty(json, "message").Should().BeTrue("envelope must contain 'message'");
    }

    // ── CT-LA-01: known valid idDetalle → 200, success=true, non-empty data ──
    [Fact]
    public async Task GetLoteriaAcumulacion_KnownValidIdDetalle_ReturnsNonEmptyData()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/acumulacion?idDetalle=1153");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        json.GetProperty("success").GetBoolean().Should().BeTrue();
        json.GetProperty("data").GetArrayLength().Should().BeGreaterThan(0);
    }

    // ── CT-LA-07: non-existent idDetalle → 200, data=[] ──
    [Fact]
    public async Task GetLoteriaAcumulacion_NonExistentIdDetalle_Returns200WithEmptyArray()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/acumulacion?idDetalle=999999");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        json.GetProperty("success").GetBoolean().Should().BeTrue();
        json.GetProperty("data").GetArrayLength().Should().Be(0);
    }

    // ── Posicion deserialized as long (bigint from SP) ──
    [Fact]
    public async Task GetLoteriaAcumulacion_ItemPosicion_IsDeserializableAsLong()
    {
        var response = await _client.GetAsync("/api/reportes/loteria/acumulacion?idDetalle=1153");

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

    private static async Task<JsonElement> ParseJsonAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body).RootElement;
    }

    private static bool HasProperty(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out _);
}
