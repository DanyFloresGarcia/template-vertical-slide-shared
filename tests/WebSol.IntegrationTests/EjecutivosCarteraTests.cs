using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class EjecutivosCarteraTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly HttpClient _client;

    public EjecutivosCarteraTests(ApiWebApplicationFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    // ── CT-EC-01: 200, Content-Type application/json ──
    [Fact]
    public async Task GetEjecutivosCartera_Returns200WithJsonContentType()
    {
        var response = await _client.GetAsync("/api/websol/ejecutivos-cartera");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    // ── CT-EC-02: envelope has codigoEjecutivo and nombreEjecutivo on each item ──
    [Fact]
    public async Task GetEjecutivosCartera_ItemsHaveCodigoAndNombreEjecutivo()
    {
        var response = await _client.GetAsync("/api/websol/ejecutivos-cartera");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        var data = json.GetProperty("data");
        data.ValueKind.Should().Be(JsonValueKind.Array);

        if (data.GetArrayLength() == 0)
            return;

        foreach (var item in data.EnumerateArray())
        {
            HasProperty(item, "codigoEjecutivo").Should().BeTrue("each item must have 'codigoEjecutivo'");
            HasProperty(item, "nombreEjecutivo").Should().BeTrue("each item must have 'nombreEjecutivo'");
        }
    }

    // ── CT-EC-03: no item with codigoEjecutivo = null ──
    [Fact]
    public async Task GetEjecutivosCartera_NoItemHasNullCodigoEjecutivo()
    {
        var response = await _client.GetAsync("/api/websol/ejecutivos-cartera");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        var data = json.GetProperty("data");

        foreach (var item in data.EnumerateArray())
        {
            item.GetProperty("codigoEjecutivo").ValueKind
                .Should().NotBe(JsonValueKind.Null, "codigoEjecutivo must never be null");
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
