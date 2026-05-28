# Test Plan — Secrets Refactor: External API Keys

Spec: [`../../specs/secrets-refactor/spec-secrets-refactor-ext-api-keys.md`](../../specs/secrets-refactor/spec-secrets-refactor-ext-api-keys.md)

---

## Estrategia

1. **Unit tests** — `GetKeyValuePairsAsync` en `AwsSecretsService` (mock `IAmazonSecretsManager`)
2. **Integration tests** — `Program.cs` startup: mock `IAmazonSecretsManager` en `WebApplicationFactory`, verificar que `PuntosInvitado:ApiKey` se inyecta y el endpoint devuelve 200
3. **Smoke test manual** — ECS QA tras deploy

---

## Fases

| Fase | Estado | Descripción |
|------|--------|-------------|
| F1 — Tests RED | ⏳ | Escribir tests antes de código |
| F2 — Implementación GREEN | ⏳ | `GetKeyValuePairsAsync` + `Program.cs` startup injection |
| F3 — Build + tests verde | ⏳ | `dotnet test` completo |
| F4 — Secret QA + ECS env var | ⏳ | Infra: crear secret Oregon, configurar ECS |
| F5 — Smoke QA | ⏳ | `GET /puntos` + `GET /etiquetas` en QA |

---

## Tabla de tests

### Unit — `AwsSecretsService.GetKeyValuePairsAsync`

| ID | Test | Caso | Estado |
|----|------|------|--------|
| CT-SR-U01 | `GetKeyValuePairsAsync_ReturnsDict_WhenSecretIsValidJson` | Secret válido `{"PuntosInvitado__ApiKey":"xyz"}` → dict con 1 entry | ⏳ |
| CT-SR-U02 | `GetKeyValuePairsAsync_ReturnsMultipleKeys_WhenSecretHasMultipleEntries` | Secret con 2+ keys → dict completo | ⏳ |
| CT-SR-U03 | `GetKeyValuePairsAsync_ThrowsInvalidOperation_WhenSecretIsNotJson` | Secret = `"plaintext"` → `InvalidOperationException` | ⏳ |
| CT-SR-U04 | `GetKeyValuePairsAsync_ThrowsInvalidOperation_WhenSecretNotFound` | `ResourceNotFoundException` → `InvalidOperationException` con mensaje claro | ⏳ |
| CT-SR-U05 | `GetKeyValuePairsAsync_ThrowsInvalidOperation_WhenSecretsManagerFails` | `AmazonSecretsManagerException` → `InvalidOperationException` | ⏳ |

### Integration — Startup injection (`Program.cs`)

| ID | Test | Caso | Estado |
|----|------|------|--------|
| CT-SR-I01 | `Startup_InjectsApiKey_WhenExtSecretNameConfigured` | `WebApplicationFactory` con mock SM que retorna `{"PuntosInvitado__ApiKey":"test-key"}` → `IOptions<PuntosInvitadoOptions>.Value.ApiKey == "test-key"` | ⏳ |
| CT-SR-I02 | `Startup_SkipsSecretLoad_WhenExtSecretNameEmpty` | `ExternalApiSecrets:SecretName` vacío → no llama SM, app arranca OK | ⏳ |
| CT-SR-I03 | `GetPuntosInvitado_Returns200_AfterStartupSecretInjection` | SM mock inyecta ApiKey → `GET /api/websol/invitados/1/puntos` con mock `IPuntosInvitadoClient` → 200 | ⏳ |
| CT-SR-I04 | `Startup_ThrowsOnBoot_WhenEnablePuntosTrue_AndSecretNameSet_AndSmFails` | Flag true + secret name set + SM lanza → app no arranca (exception propagada) | ⏳ |

### Smoke manual — QA (post-deploy)

| ID | Caso | Resultado esperado | Estado |
|----|------|-------------------|--------|
| CT-SR-S01 | `GET /api/websol/invitados/518356/puntos` | 200 + `{"success":true,"data":{"totalPuntos":...}}` | ⏳ |
| CT-SR-S02 | `GET /api/websol/invitados/88/etiquetas` | 200 + `{"success":true,"data":{"etiquetasPromociones":[...]}}` | ⏳ |
| CT-SR-S03 | `GET /api/websol/invitados/-1/puntos` | 400 (validación id) | ⏳ |
| CT-SR-S04 | `GET /api/websol/invitados/abc/etiquetas` | 404 (route no matchea) | ⏳ |
| CT-SR-S05 | ECS logs: sin `ApiKey` en texto plano | CloudWatch logs sin valor de API key | ⏳ |

---

## Setup de tests

### `WebApplicationFactory` con mock SM

```csharp
// Patrón para CT-SR-I01 y CT-SR-I03
internal class SecretsRefactorFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((ctx, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ExternalApiSecrets:SecretName"] = "test-secret",
                ["Features:EnablePuntosInvitado"] = "true",
                ["Features:EnableEtiquetasInvitado"] = "false",
                ["PuntosInvitado:BaseUrl"] = "https://fake-upstream.test"
            });
        });

        builder.ConfigureServices(services =>
        {
            // Replace IAmazonSecretsManager with mock
            var smDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IAmazonSecretsManager));
            if (smDescriptor != null) services.Remove(smDescriptor);

            var mockSm = new Mock<IAmazonSecretsManager>();
            mockSm.Setup(x => x.GetSecretValueAsync(
                    It.Is<GetSecretValueRequest>(r => r.SecretId == "test-secret"),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new GetSecretValueResponse
                {
                    SecretString = """{"PuntosInvitado__ApiKey":"test-key-injected"}"""
                });
            services.AddSingleton(mockSm.Object);

            // Mock IPuntosInvitadoClient para CT-SR-I03
            services.AddScoped<IPuntosInvitadoClient>(_ =>
                Mock.Of<IPuntosInvitadoClient>(c =>
                    c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()) ==
                    Task.FromResult(new PuntosInvitadoUpstreamResponse(true, new PuntosData("1", 100m, [])))));
        });
    }
}
```

> Nota: el mock de `IAmazonSecretsManager` debe reemplazarse **antes** de que `Program.cs` lo resuelva en el startup path. Requiere verificar si `WebApplicationFactory` permite interceptar la inyección pre-`Build()`. Si no es posible, CT-SR-I01/I03 se implementan como tests de `AwsSecretsService` + `DependencyInjection` directamente sin `WebApplicationFactory`.

---

## Cobertura objetivo

| Capa | Tests | Objetivo |
|------|-------|---------|
| `AwsSecretsService.GetKeyValuePairsAsync` | 5 unit | 100% |
| `Program.cs` startup injection | 4 integration | happy path + skip + failure |
| Smoke QA | 5 manual | antes de PR → main |
