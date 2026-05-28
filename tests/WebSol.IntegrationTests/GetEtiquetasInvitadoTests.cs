using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using WebSol.Features.GetEtiquetasInvitado;
using WebSol.Infrastructure.External.EtiquetasPromociones;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class GetEtiquetasInvitadoTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public GetEtiquetasInvitadoTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWith(Action<Mock<IEtiquetasPromocionesClient>>? setup = null)
    {
        var mock = new Mock<IEtiquetasPromocionesClient>();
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

    // ── CT-EI-I01: 200 con upstream válido ──

    [Fact]
    public async Task GetEtiquetasInvitado_Returns200_WhenUpstreamSucceeds()
    {
        var expectedResponse = new EtiquetasInvitadoResponse(
            88,
            new List<EtiquetaPromocionItem>
            {
                new(17, 1227, 228941094L, "Último Final", "etiqueta-1", "<div>etiqueta-1</div>", null)
            });

        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetEtiquetasAsync(88, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedResponse));

        var response = await client.GetAsync("/api/websol/invitados/88/etiquetas");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

        var json = await ParseJsonAsync(response);
        json.GetProperty("success").GetBoolean().Should().BeTrue();
        json.GetProperty("data").GetProperty("idJugadorUnificado").GetInt32().Should().Be(88);
        json.GetProperty("data").GetProperty("etiquetasPromociones").GetArrayLength().Should().Be(1);
    }

    // ── CT-EI-I02: 502 cuando upstream lanza HttpRequestException ──

    [Fact]
    public async Task GetEtiquetasInvitado_Returns502_WhenUpstreamThrowsHttpRequestException()
    {
        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetEtiquetasAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("upstream unavailable")));

        var response = await client.GetAsync("/api/websol/invitados/88/etiquetas");

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    // ── CT-EI-I03: 400 cuando id < 0 ──

    [Fact]
    public async Task GetEtiquetasInvitado_Returns400_WhenIdIsNegative()
    {
        var client = CreateClientWith();

        var response = await client.GetAsync("/api/websol/invitados/-5/etiquetas");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── CT-EI-I04: 404 cuando id no es int (route constraint) ──

    [Fact]
    public async Task GetEtiquetasInvitado_Returns404_WhenIdIsNotInt()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/api/websol/invitados/abc/etiquetas");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── CT-EI-I05: 404 cuando id excede int32 (route constraint) ──

    [Fact]
    public async Task GetEtiquetasInvitado_Returns404_WhenIdExceedsInt32()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/api/websol/invitados/433443564645454/etiquetas");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── CT-EI-I06: Envelope shape exacto ──

    [Fact]
    public async Task GetEtiquetasInvitado_ResponseEnvelopeHasExactlyThreeProperties()
    {
        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetEtiquetasAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new EtiquetasInvitadoResponse(1, Array.Empty<EtiquetaPromocionItem>())));

        var response = await client.GetAsync("/api/websol/invitados/1/etiquetas");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await ParseJsonAsync(response);
        var properties = json.EnumerateObject().Select(p => p.Name).ToList();

        properties.Should().Contain("data");
        properties.Should().Contain("success");
        properties.Should().Contain("message");
        properties.Should().HaveCount(3, "envelope must have exactly data, success, message");
    }

    // ── CT-EI-I07: 502 no filtra detalles internos upstream (security boundary) ──

    [Fact]
    public async Task GetEtiquetasInvitado_Returns502_WithGenericMessage_WhenUpstreamFails()
    {
        var client = CreateClientWith(mock =>
            mock.Setup(c => c.GetEtiquetasAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException(
                    "upstream 500 from https://ext-api.acity.com.pe/api-promociones-web/api/v1/invitados/88/etiquetas")));

        var response = await client.GetAsync("/api/websol/invitados/88/etiquetas");

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("ext-api.acity.com.pe", "internal upstream URL must not leak to client");
        body.Should().NotContain("Exception", "stack traces must not leak to client");
        body.Should().ContainEquivalentOf("upstream");
    }
}
