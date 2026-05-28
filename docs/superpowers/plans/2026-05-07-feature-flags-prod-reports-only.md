# Feature Flags PROD Reports Only — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Gate `EtiquetasInvitado` + `PuntosInvitado` endpoints behind runtime config flags so PROD `1.0.1` deploys with only the 5 core endpoints active, eliminating fail-fast crash and staging URLs from PROD config.

**Architecture:** IConfiguration-driven bool flags (`Features:EnableEtiquetasInvitado`, `Features:EnablePuntosInvitado`). Both DI registration AND endpoint mapping are gated. Default `false` (fail-safe). `appsettings.json` sets both to `true` so dev/QA behavior is unchanged. `appsettings.Production.json` sets both to `false` and removes the upstream URL/ApiKey blocks entirely (URLs belong in Secrets Manager, not config files).

**Tech Stack:** .NET 10 Minimal API, xUnit, FluentAssertions, Moq, WebApplicationFactory

---

## File Map

| File | Action | What changes |
|------|--------|--------------|
| `src/Modules/WebSol/DependencyInjection.cs` | Modify lines 46-75 | Wrap EtiquetasInvitado block + PuntosInvitado block each in `if (enableX)` |
| `src/Api/Endpoints/WebSolEndpoints.cs` | Modify lines 29-88 | Read flags from `app.Configuration`, wrap invitados MapGet calls |
| `src/Api/appsettings.json` | Modify | Add `"Features": { "EnableEtiquetasInvitado": true, "EnablePuntosInvitado": true }` |
| `src/Api/appsettings.Production.json` | Modify | Add `Features` both false; REMOVE `EtiquetasPromociones` + `PuntosInvitado` blocks |
| `tests/WebSol.IntegrationTests/WebApplicationFactory.cs` | Modify | Remove brittle static env-var workaround for ApiKey (flag=false means DI guard never fires) |
| `tests/WebSol.IntegrationTests/FeatureFlagsTests.cs` | Create | CT-FF-01..04 integration tests for flag=false behavior |
| `docs/specs/feature-flags-prod-reports-only/spec-feature-flags.md` | Already created | ✅ |
| `docs/test-plans/feature-flags-prod-reports-only/test-plan.md` | Already created | ✅ |

---

## Task 1: Write failing tests (RED)

**Files:**
- Create: `tests/WebSol.IntegrationTests/FeatureFlagsTests.cs`

- [ ] **Step 1: Create FeatureFlagsTests.cs**

```csharp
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
        // If DI fail-fast fires incorrectly, CreateClient() throws. If it doesn't throw, test passes.
        var act = () =>
        {
            var client = CreateClientWithFlagsDisabled();
            return client.GetAsync("/health");
        };

        await act.Should().NotThrowAsync(
            "application must start cleanly when feature flags are disabled — no ApiKey or BaseUrl required");
    }
}
```

- [ ] **Step 2: Run tests — verify they FAIL**

```bash
dotnet test tests/WebSol.IntegrationTests --filter "ClassName=WebSol.IntegrationTests.FeatureFlagsTests" -v
```

Expected output: tests fail because endpoints still return non-404 (feature flags not implemented yet). CT-FF-04 may fail with `InvalidOperationException: PuntosInvitado:ApiKey is required`.

---

## Task 2: Gate DI registration in DependencyInjection.cs

**Files:**
- Modify: `src/Modules/WebSol/DependencyInjection.cs`

Current lines 46-75 register EtiquetasInvitado and PuntosInvitado unconditionally. Replace the entire `else` block (lines 34-76) with this:

- [ ] **Step 1: Edit DependencyInjection.cs**

Replace the block starting at `// HTTP proxy handlers` (current line 46) through end of `else` block (line 76). The full new `else` block content:

```csharp
        else
        {
            // API handlers
            services.AddScoped<Infrastructure.Repositories.LoteriaAcumulacionRepository>();
            services.AddScoped<Infrastructure.Repositories.SorteoAcumulacionRepository>();
            services.AddScoped<Infrastructure.Repositories.PromocionResultadoRepository>();
            services.AddScoped<Infrastructure.Repositories.EjecutivoCarteraRepository>();
            services.AddScoped<Features.GetLoteriaAcumulacion.GetLoteriaAcumulacionHandler>();
            services.AddScoped<Features.GetSorteoAcumulacion.GetSorteoAcumulacionHandler>();
            services.AddScoped<Features.GetPromocionResultado.GetPromocionResultadoHandler>();
            services.AddScoped<Features.ListarEjecutivosCartera.ListarEjecutivosCarteraHandler>();

            var enableEtiquetas = config.GetValue<bool>("Features:EnableEtiquetasInvitado", defaultValue: false);
            var enablePuntos = config.GetValue<bool>("Features:EnablePuntosInvitado", defaultValue: false);

            if (enableEtiquetas)
            {
                var etiquetasBaseUrl = config[$"{EtiquetasPromocionesOptions.SectionName}:BaseUrl"];
                if (string.IsNullOrWhiteSpace(etiquetasBaseUrl))
                    throw new InvalidOperationException("EtiquetasPromociones:BaseUrl is required.");

                services.Configure<EtiquetasPromocionesOptions>(config.GetSection(EtiquetasPromocionesOptions.SectionName));
                services.AddHttpClient<IEtiquetasPromocionesClient, EtiquetasPromocionesClient>()
                    .AddStandardResilienceHandler(opts =>
                    {
                        opts.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
                        opts.Retry.MaxRetryAttempts = 1;
                    });
                services.AddScoped<GetEtiquetasInvitadoHandler>();
            }

            if (enablePuntos)
            {
                var puntosBaseUrl = config[$"{PuntosInvitadoOptions.SectionName}:BaseUrl"];
                var puntosApiKey = config[$"{PuntosInvitadoOptions.SectionName}:ApiKey"];
                if (string.IsNullOrWhiteSpace(puntosBaseUrl))
                    throw new InvalidOperationException("PuntosInvitado:BaseUrl is required.");
                if (string.IsNullOrWhiteSpace(puntosApiKey))
                    throw new InvalidOperationException(
                        "PuntosInvitado:ApiKey is required (use user-secrets in dev, Secrets Manager in prod).");

                services.Configure<PuntosInvitadoOptions>(config.GetSection(PuntosInvitadoOptions.SectionName));
                services.AddHttpClient<IPuntosInvitadoClient, PuntosInvitadoClient>()
                    .AddStandardResilienceHandler(opts =>
                    {
                        opts.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
                        opts.Retry.MaxRetryAttempts = 1;
                    });
                services.AddScoped<GetPuntosInvitadoHandler>();
            }
        }
```

- [ ] **Step 2: Verify build**

```bash
dotnet build src/Modules/WebSol
```

Expected: `Build succeeded. 0 Error(s).`

---

## Task 3: Gate endpoint mapping in WebSolEndpoints.cs

**Files:**
- Modify: `src/Api/Endpoints/WebSolEndpoints.cs`

Replace the entire `// ── Invitados endpoints ──` section (lines 29-88). The `// ── Reporte ...` sections remain untouched.

- [ ] **Step 1: Edit WebSolEndpoints.cs**

Replace lines 29-88 (the two MapGet invitados calls) with:

```csharp
        // ── Invitados endpoints (feature-gated) ──
        var enableEtiquetas = app.Configuration.GetValue<bool>("Features:EnableEtiquetasInvitado", defaultValue: false);
        var enablePuntos = app.Configuration.GetValue<bool>("Features:EnablePuntosInvitado", defaultValue: false);

        if (enableEtiquetas || enablePuntos)
        {
            var invitados = app.MapGroup("/api/websol")
                .WithTags("WebSol Invitados");

            if (enableEtiquetas)
            {
                invitados.MapGet("/invitados/{id:int}/etiquetas", async (
                    int id,
                    GetEtiquetasInvitadoHandler handler,
                    CancellationToken ct) =>
                {
                    if (id < 0)
                        return Results.BadRequest(new ErrorResponse("El parámetro 'id' debe ser mayor o igual a 0."));
                    var result = await handler.HandleAsync(new GetEtiquetasInvitadoQuery(id), ct);
                    return ApiResults.From(result);
                })
                .WithName("GetEtiquetasInvitado")
                .WithSummary("Etiquetas de promociones por invitado")
                .WithDescription("Proxy hacia api-promociones-web. Retorna etiquetas activas de promociones para el invitado dado.")
                .Produces<ApiResponse<EtiquetasInvitadoResponse>>(200)
                .Produces<ErrorResponse>(400)
                .Produces<ErrorResponse>(502);
            }

            if (enablePuntos)
            {
                invitados.MapGet("/invitados/{id:int}/puntos", async (
                    int id,
                    GetPuntosInvitadoHandler handler,
                    CancellationToken ct) =>
                {
                    if (id < 0)
                        return Results.BadRequest(new ErrorResponse("El parámetro 'id' debe ser mayor o igual a 0."));

                    var result = await handler.HandleAsync(new GetPuntosInvitadoQuery(id), ct);
                    return ApiResults.From(result);
                })
                .WithName("GetPuntosInvitado")
                .WithSummary("Puntos históricos del invitado (sin rango de fechas)")
                .WithDescription(
                    """
                    Proxy hacia upstream `staging/points` (AWS API Gateway externo).

                    Retorna **todo el histórico** de puntos físicos del invitado. Frontend hace match por fecha
                    con puntos online de otro origen y reemplaza valores cuando coinciden.

                    ## Parámetros
                    - **id** (route, requerido): identificador del jugador online. Debe ser >= 0.

                    ## Response
                    Envelope `ApiResponse<PuntosInvitadoResponse>` con `idJugador`, `totalPuntos` (suma) y array
                    `detallesPuntos` con items `{fecha, totalPuntos}` por día.

                    ## Errores
                    - 400: id < 0.
                    - 404: id no es int o excede int32 (route constraint).
                    - 502: upstream no disponible (cualquier 4xx/5xx/timeout/network/unparseable).

                    ## Ejemplo
                    `GET /api/websol/invitados/518356/puntos`
                    """)
                .Produces<ApiResponse<PuntosInvitadoResponse>>(200)
                .Produces<ErrorResponse>(400)
                .Produces<ErrorResponse>(502);
            }
        }
```

- [ ] **Step 2: Verify build**

```bash
dotnet build src/Api
```

Expected: `Build succeeded. 0 Error(s).`

---

## Task 4: Update appsettings config files

**Files:**
- Modify: `src/Api/appsettings.json`
- Modify: `src/Api/appsettings.Production.json`

- [ ] **Step 1: Add Features section to appsettings.json**

Add after the `"PuntosInvitado"` block (before closing `}`):

```json
{
  "Database": { ... },
  "SpSchema": { ... },
  "EtiquetasPromociones": { ... },
  "PuntosInvitado": { ... },
  "Features": {
    "EnableEtiquetasInvitado": true,
    "EnablePuntosInvitado": true
  }
}
```

Full replacement of `appsettings.json`:

```json
{
  "Database": {
    "DbSecretName": null,
    "DbEtlExecutiveSecretName": null,
    "DbReportingSecretName": null,
    "FsEtlExecutiveSecretName": null
  },
  "SpSchema": {
    "Proyeccion": "sch_proyeccion",
    "Ganadores": "sch_ganadores",
    "Audiencia": "sch_audiencia",
    "Participacion": "sch_participacion"
  },
  "EtiquetasPromociones": {
    "BaseUrl": "https://ext-api.acity.com.pe/api-promociones-web",
    "TimeoutSeconds": 5,
    "RetryCount": 1
  },
  "PuntosInvitado": {
    "BaseUrl": "https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging",
    "ApiKey": "",
    "TimeoutSeconds": 5,
    "RetryCount": 1
  },
  "Features": {
    "EnableEtiquetasInvitado": true,
    "EnablePuntosInvitado": true
  }
}
```

Note: EtiquetasPromociones + PuntosInvitado blocks stay in appsettings.json for dev use. They will be moved to Secrets Manager in a future sprint.

- [ ] **Step 2: Replace appsettings.Production.json**

```json
{
  "WebSol": {
    "Database": {
      "PromotionSecretName": "secret-col-satelite-api_integracion_prod",
      "PromotionResultadoSecretName": "secret-col-satelite-api_integracion_prod"
    }
  },
  "SpSchema": {
    "Proyeccion": "sch_colsat",
    "Ganadores": "sch_colsat",
    "Audiencia": "sch_colsat",
    "Participacion": "sch_colsat"
  },
  "Features": {
    "EnableEtiquetasInvitado": false,
    "EnablePuntosInvitado": false
  }
}
```

EtiquetasPromociones and PuntosInvitado blocks are REMOVED. Flags=false means DI never reads those values.

---

## Task 5: Update WebApplicationFactory to remove brittle workaround

**Files:**
- Modify: `tests/WebSol.IntegrationTests/WebApplicationFactory.cs`

The static constructor set `PuntosInvitado__ApiKey` because the fail-fast guard always fired. Now with flags=true in appsettings.json + test env (Development), the guard still fires — so we keep the env var. BUT we remove the comment that called it a workaround and document why it's correct.

- [ ] **Step 1: Update WebApplicationFactory.cs**

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace WebSol.IntegrationTests;

public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    static ApiWebApplicationFactory()
    {
        // Tests run with Features:EnablePuntosInvitado=true (from appsettings.json).
        // DI fail-fast requires ApiKey when flag is true. Provide a test placeholder.
        // Real value comes from Secrets Manager in deployed environments.
        Environment.SetEnvironmentVariable("PuntosInvitado__ApiKey", "test-api-key");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.SetBasePath(
                Path.Combine(Directory.GetCurrentDirectory(), ".."))
                .AddJsonFile("appsettings.json", optional: true);
        });
    }
}
```

- [ ] **Step 2: Verify build**

```bash
dotnet build tests/WebSol.IntegrationTests
```

Expected: `Build succeeded. 0 Error(s).`

---

## Task 6: Run all tests — verify GREEN

- [ ] **Step 1: Run new feature flag tests**

```bash
dotnet test tests/WebSol.IntegrationTests --filter "ClassName=WebSol.IntegrationTests.FeatureFlagsTests" -v
```

Expected:
```
CT-FF-01 PASS — 404 on /puntos when flag=false
CT-FF-02 PASS — 404 on /etiquetas when flag=false
CT-FF-03 PASS — /ejecutivos-cartera not 404 when flags=false
CT-FF-04 PASS — app starts without exception when flags=false
```

- [ ] **Step 2: Run full integration test suite (regression)**

```bash
dotnet test tests/WebSol.IntegrationTests -v
```

Expected: All tests PASS including existing CT-PI-* (GetPuntosInvitadoTests) and CT-EI-* (GetEtiquetasInvitadoTests). These run with flags=true (default from appsettings.json).

- [ ] **Step 3: Run all tests**

```bash
dotnet test
```

Expected: All green. 0 failures.

---

## Task 7: Commit atómico (spec + tests + impl + config)

- [ ] **Step 1: Stage all changed files**

```bash
git add docs/specs/feature-flags-prod-reports-only/spec-feature-flags.md
git add docs/test-plans/feature-flags-prod-reports-only/test-plan.md
git add docs/superpowers/plans/2026-05-07-feature-flags-prod-reports-only.md
git add src/Modules/WebSol/DependencyInjection.cs
git add src/Api/Endpoints/WebSolEndpoints.cs
git add src/Api/appsettings.json
git add src/Api/appsettings.Production.json
git add tests/WebSol.IntegrationTests/WebApplicationFactory.cs
git add tests/WebSol.IntegrationTests/FeatureFlagsTests.cs
```

- [ ] **Step 2: Commit**

```bash
git commit -m "feat: feature flags gate invitados endpoints — PROD 1.0.1 reports-only

Features:EnableEtiquetasInvitado + EnablePuntosInvitado gate DI registration
and endpoint mapping. PROD config defaults both to false — only 5 core endpoints
active. Dev/QA unchanged (appsettings.json defaults both to true).

Removes staging URLs and ApiKey placeholders from appsettings.Production.json.
Adds CT-FF-01..04 integration tests for flag=false behavior.

Spec: docs/specs/feature-flags-prod-reports-only/spec-feature-flags.md
Test plan: docs/test-plans/feature-flags-prod-reports-only/test-plan.md"
```

---

## Task 8: Docker build + tag 1.0.1 + push ECR PROD

- [ ] **Step 1: Build Docker image**

```bash
docker build -t col-satelites-integration:1.0.1 .
```

Expected: `Successfully built <hash>` / `Successfully tagged col-satelites-integration:1.0.1`

- [ ] **Step 2: ECR login PROD (us-east-1)**

```bash
aws ecr get-login-password --region us-east-1 --profile JackAcity | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-east-1.amazonaws.com
```

Expected: `Login Succeeded`

- [ ] **Step 3: Tag for ECR PROD**

```bash
docker tag col-satelites-integration:1.0.1 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.1
```

- [ ] **Step 4: Push to ECR PROD**

```bash
docker push 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.1
```

Expected: All layers pushed, `digest: sha256:...` printed.

- [ ] **Step 5: Hand off to Angelo**

Enviar a Angelo:
- Imagen: `426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.1`
- Actualizar task definition PROD con esta imagen
- Smoke test esperado: `GET /health` → 200, `GET /api/reportes/loteria/acumulacion?idDetalle=1153` → 200/data, `GET /api/websol/invitados/1/puntos` → **404** (confirmado flag=false funcionando)

---

## Self-Review

### Spec coverage check

| Req | Task |
|-----|------|
| `Features:EnableEtiquetasInvitado` gate DI | Task 2 |
| `Features:EnablePuntosInvitado` gate DI | Task 2 |
| Endpoints gated in MapWebSolEndpoints | Task 3 |
| appsettings.Production.json flags=false | Task 4 |
| appsettings.json defaults=true | Task 4 |
| Staging URL removed from PROD config | Task 4 |
| CT-FF-01..04 tests | Task 1 |
| Regression CT-PI-* CT-EI-* | Task 6 |
| Commit atómico | Task 7 |
| Docker push 1.0.1 | Task 8 |

All requirements covered. ✅

### Type consistency check

- `GetValue<bool>("Features:EnableEtiquetasInvitado", defaultValue: false)` — same key used in both DI and Endpoints ✅
- `GetValue<bool>("Features:EnablePuntosInvitado", defaultValue: false)` — same key ✅
- `FeatureFlagsTests` uses `"Features:EnableEtiquetasInvitado"` and `"Features:EnablePuntosInvitado"` matching exactly ✅

### Placeholder scan

None found. All code blocks are complete and runnable. ✅
