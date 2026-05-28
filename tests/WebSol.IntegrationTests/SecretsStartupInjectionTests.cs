using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using WebSol.Features.GetPuntosInvitado;
using WebSol.Infrastructure.External.PuntosInvitado;
using Xunit;

namespace WebSol.IntegrationTests;

// CT-SR-I02: Startup salta SM cuando ExternalApiSecrets:SecretName está vacío.
// PuntosInvitado:ApiKey llega por env var (set en ApiWebApplicationFactory), igual que todos los tests.
public sealed class SecretsStartupSkipTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public SecretsStartupSkipTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Startup_StartsNormally_WhenExternalApiSecretNameIsEmpty()
    {
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ExternalApiSecrets:SecretName"] = ""
                });
            });

            builder.ConfigureServices(services =>
            {
                var mock = new Mock<IPuntosInvitadoClient>();
                mock.Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new PuntosInvitadoResponse(1, 0m, Array.Empty<DetallePuntoItem>()));
                services.AddSingleton(mock.Object);
            });
        }).CreateClient();

        var response = await client.GetAsync("/api/websol/invitados/1/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "app debe arrancar y procesar requests sin llamar SM");
    }
}

// CT-SR-I01: Cuando PuntosInvitado:ApiKey está en IConfiguration (sea por SM o env var),
// fluye correctamente a IOptions<PuntosInvitadoOptions> y el endpoint responde 200.
// Nota: BuildServiceProvider() en Program.cs usa el DI pre-override. Los unit tests CT-SR-U01-U05
// cubren GetKeyValuePairsAsync. Este test verifica el downstream binding Config → IOptions → endpoint.
public sealed class SecretsConfigBindingTests
{
    private sealed class KeyInConfigFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    // Simula resultado de SM injection (o env var en dev):
                    // La key llega a IConfiguration por cualquier vía → IOptions la recibe.
                    ["ExternalApiSecrets:SecretName"] = "",
                    ["Features:EnablePuntosInvitado"] = "true",
                    ["Features:EnableEtiquetasInvitado"] = "false",
                    ["PuntosInvitado:BaseUrl"] = "https://fake-upstream.test",
                    ["PuntosInvitado:ApiKey"] = "test-key-bound-via-config"
                });
            });

            builder.ConfigureServices(services =>
            {
                var mock = new Mock<IPuntosInvitadoClient>();
                mock.Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new PuntosInvitadoResponse(1, 0m, Array.Empty<DetallePuntoItem>()));
                services.AddSingleton(mock.Object);
            });
        }
    }

    // CT-SR-I01: ApiKey en IConfiguration → IOptions<PuntosInvitadoOptions> la recibe
    [Fact]
    public async Task ApiKey_BindsToOptions_WhenPresentInConfiguration()
    {
        await using var factory = new KeyInConfigFactory();

        var options = factory.Services.GetRequiredService<IOptions<PuntosInvitadoOptions>>();

        options.Value.ApiKey.Should().Be("test-key-bound-via-config",
            "IOptions<PuntosInvitadoOptions> debe reflejar la key cuando está en IConfiguration");
    }

    // CT-SR-I01b: endpoint /puntos → 200 con la key correctamente bound
    [Fact]
    public async Task GetPuntosEndpoint_Returns200_WhenApiKeyBoundFromConfig()
    {
        await using var factory = new KeyInConfigFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/websol/invitados/1/puntos");

        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "endpoint debe funcionar cuando ApiKey está en IConfiguration");
    }
}

// CT-SR-I04: AddWebSolModule lanza InvalidOperationException cuando flag=true pero ApiKey vacía.
// Testea directamente DependencyInjection.cs sin WebApplicationFactory (evita conflicto con env vars de proceso).
public sealed class SecretsFailFastTests
{
    [Fact]
    public void AddWebSolModule_ThrowsInvalidOperation_WhenPuntosEnabledButApiKeyEmpty()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Features:EnablePuntosInvitado"] = "true",
                ["Features:EnableEtiquetasInvitado"] = "false",
                ["PuntosInvitado:BaseUrl"] = "https://fake-upstream.test",
                ["PuntosInvitado:ApiKey"] = ""
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        var act = () => services.AddWebSolModule(config);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*PuntosInvitado:ApiKey*required*",
                "DependencyInjection.cs debe fallar rápido si flag=true pero key ausente o vacía");
    }
}
