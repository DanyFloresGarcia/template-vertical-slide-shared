using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using Polly;
using WebSol.Infrastructure.External.EtiquetasPromociones;

namespace WebSol.UnitTests.Infrastructure;

public class EtiquetasPromocionesClientTests
{
    // ---------------------------------------------------------------------------
    // Helper — upstream JSON envelope shape
    // ---------------------------------------------------------------------------

    private static string BuildUpstreamJson(int idJugador, bool success = true, int itemCount = 1)
    {
        var items = success
            ? string.Join(",", Enumerable.Range(1, itemCount).Select(i => $$"""
                {
                  "idPromocion": {{10 + i}},
                  "idEjecucionSegmento": {{1200 + i}},
                  "idParticipante": {{228941094L + i}},
                  "tipoEtiqueta": "Último Final",
                  "etiqueta": "etiqueta-{{i}}",
                  "etiquetaHTML": "<div>etiqueta-{{i}}</div>",
                  "nombrePromocion": null
                }
              """))
            : string.Empty;

        return $$"""
            {
              "status": 200,
              "success": {{(success ? "true" : "false")}},
              "message": null,
              "errors": null,
              "data": {
                "idJugadorUnificado": {{idJugador}},
                "etiquetasPromociones": [{{items}}]
              }
            }
            """;
    }

    private static HttpResponseMessage OkJson(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    // ---------------------------------------------------------------------------
    // Builder — creates client wired to mock handler via ServiceCollection
    // (same Polly pipeline as production DI registration)
    // ---------------------------------------------------------------------------

    private static (IEtiquetasPromocionesClient client, Mock<HttpMessageHandler> handlerMock)
        BuildClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send,
                    int timeoutSeconds = 5, int retryCount = 1)
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .Returns(send);

        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<EtiquetasPromocionesOptions>(opts =>
        {
            opts.BaseUrl = "https://test.localhost";
            opts.ApiKey = "test-api-key";
            opts.TimeoutSeconds = timeoutSeconds;
            opts.RetryCount = retryCount;
        });
        services.AddHttpClient<IEtiquetasPromocionesClient, EtiquetasPromocionesClient>()
            .ConfigurePrimaryHttpMessageHandler(() => handlerMock.Object)
            .AddStandardResilienceHandler(opts =>
            {
                opts.AttemptTimeout.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
                opts.Retry.MaxRetryAttempts = retryCount;
                opts.Retry.Delay = TimeSpan.Zero;
                opts.Retry.BackoffType = DelayBackoffType.Constant;
            });

        var sp = services.BuildServiceProvider();
        return (sp.GetRequiredService<IEtiquetasPromocionesClient>(), handlerMock);
    }

    // ---------------------------------------------------------------------------
    // CT-EI-C04: Header x-api-key enviado en cada request
    [Fact]
    public async Task GetEtiquetasAsync_SendsApiKeyHeader_OnEveryRequest()
    {
        HttpRequestMessage? captured = null;
        var (client, _) = BuildClient((req, _) =>
        {
            captured = req;
            return Task.FromResult(OkJson(BuildUpstreamJson(88, itemCount: 1)));
        });

        await client.GetEtiquetasAsync(88);

        captured.Should().NotBeNull();
        captured!.Headers.TryGetValues("x-api-key", out var values).Should().BeTrue();
        values!.Single().Should().Be("test-api-key");
    }

    // CT-EI-C05: Upstream 500 dos veces (retries agotados) → lanza HttpRequestException
    [Fact]
    public async Task GetEtiquetasAsync_ThrowsHttpRequestException_WhenAllRetriesExhausted()
    {
        var (client, _) = BuildClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)),
            retryCount: 1);

        var act = async () => await client.GetEtiquetasAsync(88);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    // CT-EI-C01: Cliente reintenta 1x en HTTP 500 → segunda llamada 200 → OK
    // ---------------------------------------------------------------------------

    [Fact]
    public async Task GetEtiquetasAsync_RetriesOnce_WhenFirstResponseIs500()
    {
        var callCount = 0;
        var (client, handlerMock) = BuildClient((_, _) =>
        {
            callCount++;
            if (callCount == 1)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
            return Task.FromResult(OkJson(BuildUpstreamJson(88, itemCount: 3)));
        });

        var result = await client.GetEtiquetasAsync(88);

        result.Should().NotBeNull();
        result.IdJugadorUnificado.Should().Be(88);
        result.EtiquetasPromociones.Should().HaveCount(3);

        handlerMock.Protected().Verify(
            "SendAsync",
            Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }

    // ---------------------------------------------------------------------------
    // CT-EI-C02: Cliente NO reintenta en HTTP 400 → solo 1 llamada, lanza error
    // ---------------------------------------------------------------------------

    [Fact]
    public async Task GetEtiquetasAsync_DoesNotRetry_WhenResponseIs400()
    {
        var (client, handlerMock) = BuildClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)));

        var act = async () => await client.GetEtiquetasAsync(88);

        await act.Should().ThrowAsync<HttpRequestException>();

        handlerMock.Protected().Verify(
            "SendAsync",
            Times.Exactly(1),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }

    // ---------------------------------------------------------------------------
    // CT-EI-C03: Cliente reintenta en timeout (AttemptTimeout cancela 1er intento)
    // ---------------------------------------------------------------------------

    [Fact]
    public async Task GetEtiquetasAsync_RetriesOnce_WhenFirstAttemptTimesOut()
    {
        var callCount = 0;
        var (client, _) = BuildClient(
            async (_, ct) =>
            {
                callCount++;
                if (callCount == 1)
                {
                    // Delay longer than AttemptTimeout (200ms) — Polly cancels this
                    await Task.Delay(TimeSpan.FromSeconds(10), ct);
                    throw new TaskCanceledException("simulated timeout");
                }
                return OkJson(BuildUpstreamJson(88, itemCount: 1));
            },
            timeoutSeconds: 1, // short AttemptTimeout for deterministic test
            retryCount: 1);

        var result = await client.GetEtiquetasAsync(88);

        result.Should().NotBeNull();
        callCount.Should().Be(2);
    }
}
