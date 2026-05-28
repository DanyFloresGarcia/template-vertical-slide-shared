using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using WebSol.Features.GetPuntosInvitado;
using WebSol.Infrastructure.External.PuntosInvitado;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class GetPuntosInvitadoTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;
    private const int PlayerId = 518356;

    public GetPuntosInvitadoTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWith(Action<Mock<IPuntosInvitadoClient>>? setup = null)
    {
        var mock = new Mock<IPuntosInvitadoClient>();
        setup?.Invoke(mock);

        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton(mock.Object);
            });
        }).CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    private static async Task<JsonElement> ParseJsonAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body).RootElement;
    }

    // CT-PI-I01: 200 con upstream válido
    [Fact]
    public async Task GetPuntosInvitado_Returns200_WhenUpstreamSucceeds()
    {
        var expected = new PuntosInvitadoResponse(
            PlayerId,
            1298.43m,
            new List<DetallePuntoItem>
            {
                new("2026-04-03", 374.72m),
                new("2026-04-04", 248.89m),
                new("2026-04-05", 674.82m)
            });

        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetPuntosAsync(PlayerId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected));

        var response = await client.GetAsync($"/api/websol/invitados/{PlayerId}/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

        var json = await ParseJsonAsync(response);
        json.GetProperty("success").GetBoolean().Should().BeTrue();
        json.GetProperty("data").GetProperty("idJugador").GetInt32().Should().Be(PlayerId);
        json.GetProperty("data").GetProperty("totalPuntos").GetDecimal().Should().Be(1298.43m);
        json.GetProperty("data").GetProperty("detallesPuntos").GetArrayLength().Should().Be(3);

        var firstItem = json.GetProperty("data").GetProperty("detallesPuntos")[0];
        firstItem.GetProperty("fecha").GetString().Should().Be("2026-04-03");
        firstItem.GetProperty("totalPuntos").GetDecimal().Should().Be(374.72m);
    }

    // CT-PI-I02: 502 cuando upstream lanza HttpRequestException
    [Fact]
    public async Task GetPuntosInvitado_Returns502_WhenUpstreamThrowsHttpRequestException()
    {
        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("upstream unavailable")));

        var response = await client.GetAsync($"/api/websol/invitados/{PlayerId}/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    // CT-PI-I03: 400 cuando id < 0
    [Fact]
    public async Task GetPuntosInvitado_Returns400_WhenIdIsNegative()
    {
        var client = CreateClientWith();

        var response = await client.GetAsync("/api/websol/invitados/-5/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // CT-PI-I04: 404 cuando id no es int (route constraint)
    [Fact]
    public async Task GetPuntosInvitado_Returns404_WhenIdIsNotInt()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/api/websol/invitados/abc/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // CT-PI-I05: Envelope shape exacto
    [Fact]
    public async Task GetPuntosInvitado_ResponseEnvelopeHasExactlyThreeProperties()
    {
        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PuntosInvitadoResponse(1, 0m, Array.Empty<DetallePuntoItem>())));

        var response = await client.GetAsync("/api/websol/invitados/1/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        var properties = json.EnumerateObject().Select(p => p.Name).ToList();

        properties.Should().Contain("data");
        properties.Should().Contain("success");
        properties.Should().Contain("message");
        properties.Should().HaveCount(3, "envelope must have exactly data, success, message");
    }

    // CT-PI-I06: 502 no filtra URL upstream ni API key (security boundary)
    [Fact]
    public async Task GetPuntosInvitado_Returns502_DoesNotLeakUpstreamUrlOrApiKey()
    {
        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException(
                    "upstream 500 from https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging/points " +
                    "x-api-key=iOqlgecfQL3W3pTK9d2Bya8q1L9KMxa18L6T9IAP")));

        var response = await client.GetAsync($"/api/websol/invitados/{PlayerId}/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("hv3kw5fpq3", "internal upstream URL must not leak to client");
        body.Should().NotContain("x-api-key", "API key header name must not leak to client");
        body.Should().NotContain("iOqlgecfQL3W3pTK9d2Bya8q1L9KMxa18L6T9IAP", "API key value must not leak to client");
        body.Should().NotContain("Exception", "stack traces must not leak to client");
        body.Should().ContainEquivalentOf("upstream");
    }
}
