using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class SorteoAcumulacionTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly HttpClient _client;

    public SorteoAcumulacionTests(ApiWebApplicationFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    // ── CT-SA-08: missing idDetalle → 400 with "error" key ──
    [Fact]
    public async Task GetSorteoAcumulacion_WithoutIdDetalle_Returns400WithErrorKey()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/acumulacion");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var json = await ParseJsonAsync(response);
        HasProperty(json, "error").Should().BeTrue("body must contain 'error' key on 400");
    }

    // ── CT-SA-10: valid request → envelope has data, success, message ──
    [Fact]
    public async Task GetSorteoAcumulacion_ValidRequest_EnvelopeHasRequiredKeys()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/acumulacion?idDetalle=1150");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        HasProperty(json, "data").Should().BeTrue("envelope must contain 'data'");
        HasProperty(json, "success").Should().BeTrue("envelope must contain 'success'");
        HasProperty(json, "message").Should().BeTrue("envelope must contain 'message'");
    }

    // ── CT-SA-01: known valid idDetalle → 200, success=true, data is array ──
    [Fact]
    public async Task GetSorteoAcumulacion_KnownValidIdDetalle_ReturnsSuccessWithDataArray()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/acumulacion?idDetalle=1150");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        json.GetProperty("success").GetBoolean().Should().BeTrue();
        json.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Array);
    }

    // ── Posicion deserialized as long ──
    [Fact]
    public async Task GetSorteoAcumulacion_ItemPosicion_IsDeserializableAsLong()
    {
        var response = await _client.GetAsync("/api/reportes/sorteo/acumulacion?idDetalle=1150");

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
