using System.Collections.Generic;
using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace WebSol.IntegrationTests;

public sealed class FeatureFlagsTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public FeatureFlagsTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithFlagsDisabled()
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Features:EnableEtiquetasInvitado"] = "false",
                    ["Features:EnablePuntosInvitado"] = "false"
                });
            });
        }).CreateClient();
    }

    // CT-FF-01
    [Fact]
    public async Task GetPuntosInvitado_Returns404_WhenFeatureFlagDisabled()
    {
        var client = CreateClientWithFlagsDisabled();
        var response = await client.GetAsync("/api/websol/invitados/1/puntos");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // CT-FF-02
    [Fact]
    public async Task GetEtiquetasInvitado_Returns404_WhenFeatureFlagDisabled()
    {
        var client = CreateClientWithFlagsDisabled();
        var response = await client.GetAsync("/api/websol/invitados/1/etiquetas");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // CT-FF-03: core endpoints survive flags=false
    [Fact]
    public async Task GetEjecutivosCartera_IsNotAffectedByFeatureFlags()
    {
        var client = CreateClientWithFlagsDisabled();
        var response = await client.GetAsync("/api/websol/ejecutivos-cartera");
        response.StatusCode.Should().NotBe(HttpStatusCode.NotFound,
            "core endpoints must remain active regardless of feature flags");
    }

    // CT-FF-04: app starts without throwing when both flags disabled
    [Fact]
    public async Task Application_StartsWithoutException_WhenBothFlagsDisabled()
    {
        var act = async () =>
        {
            var client = CreateClientWithFlagsDisabled();
            await client.GetAsync("/health");
        };

        await act.Should().NotThrowAsync(
            "application must start cleanly when feature flags are disabled — no ApiKey or BaseUrl required");
    }
}
