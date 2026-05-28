using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace WebSol.IntegrationTests;

public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    static ApiWebApplicationFactory()
    {
        // Provide secrets required by Program.cs's WebApplication.CreateBuilder before
        // ConfigureAppConfiguration runs. Tests mock the HTTP client, so placeholders suffice.
        Environment.SetEnvironmentVariable("PuntosInvitado__ApiKey", "test-api-key");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Ensure appsettings.json from Api project is loaded (it is by default,
            // but we set base path explicitly to be safe when running from tests dir)
            config.SetBasePath(
                Path.Combine(Directory.GetCurrentDirectory(), ".."))
                .AddJsonFile("appsettings.json", optional: true);
        });
    }
}
