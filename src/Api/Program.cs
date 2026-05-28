using Api.Extensions;
using Api.Middlewares;
using Api.Endpoints;
using WebSol;
using CRMAtlanticCloud;
using Shared.Providers.Firestore;
using Shared.Providers.Sql;
using Shared.Providers.Secrets;
using Shared.Providers.Crypto;
using Amazon.SecretsManager;
using Scalar.AspNetCore;
using Shared.Abstractions.Models;
using Shared.Abstractions.Interfaces;
using Dapper;

// Permite mapear snake_case de SQL → PascalCase en C# (codigo_ejecutivo → CodigoEjecutivo)
DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

// Register shared providers

// Register CryptoService with encryption key from configuration
var encryptionKey = builder.Configuration["Encryption:Key"] ?? "default-encryption-key-change-in-production";
builder.Services.AddScoped<Shared.Abstractions.Interfaces.ICryptoService>(provider =>
    new CryptoService(encryptionKey));

// Providers (igual que en Lambda)
builder.Services.AddSecretsProvider();
builder.Services.AddSqlDatabase();
builder.Services.AddFirestore();

// Inyectar API keys externas desde Secrets Manager antes de registrar módulos.
// Usa IAmazonSecretsManager ya registrado — tests pueden reemplazarlo via ConfigureServices.
var extApiSecretName = builder.Configuration["ExternalApiSecrets:SecretName"];
if (!string.IsNullOrWhiteSpace(extApiSecretName))
{
    await using var tempProvider = builder.Services.BuildServiceProvider();
    var secretsService = tempProvider.GetRequiredService<ISecretsService>();
    var pairs = await secretsService.GetKeyValuePairsAsync(extApiSecretName);
    foreach (var (key, value) in pairs)
        builder.Configuration[key.Replace("__", ":")] = value;
}

builder.Services.Configure<SpSchemaOptions>(
    builder.Configuration.GetSection(SpSchemaOptions.SectionName));

builder.Services.AddWebSolModule(builder.Configuration);
builder.Services.AddCRMAtlanticCloudModule();

builder.Services.AddApiServices();
builder.Services.AddOpenApiDocumentation();

var app = builder.Build();

// 4. Activación de la Documentación en Desarrollo
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // Genera el JSON: /openapi/v1.json
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("API Col Satelites");
        options.WithOpenApiRoutePattern("/openapi/{documentName}.json");
    });
}

app.UseSecurityHeaders();
app.UseCorrelation();
app.UseMiddleware<LoggingMiddleware>();
app.UseMiddleware<ExceptionMiddleware>();

// Map health check endpoints
app.MapHealthCheckEndpoints();
app.MapApiEndpoints();

app.Run();

// Marker for WebApplicationFactory in integration tests
public partial class Program { }
