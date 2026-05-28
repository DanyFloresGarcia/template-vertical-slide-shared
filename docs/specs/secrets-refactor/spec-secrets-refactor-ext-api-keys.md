# Spec: Secrets Refactor — External API Keys

**Feature**: `secrets-refactor/ext-api-keys`
**Estado**: 📝 Draft
**Fecha**: 2026-05-09
**Autores**: JackAcity

---

## Qué

Cargar las API keys de servicios externos (upstream HTTP) desde AWS Secrets Manager en lugar de `IConfiguration` (appsettings/env vars). Primer caso: `PuntosInvitado:ApiKey`.

## Por qué

`PuntosInvitado:ApiKey` es una credencial que no debe existir en ningún artefacto de configuración (appsettings, ECS env var, CI/CD). Debe vivir exclusivamente en AWS Secrets Manager, rotable sin redeploy de código.

Patrón consistente con las DB credentials (`PromotionSecretName`) — mismo mecanismo, secret diferente.

---

## Contexto

### Patrón DB credentials (referencia)

```
appsettings.Production.json → "WebSol:Database:PromotionSecretName": "secret-col-satelite-api_integracion_prod"
QA override → ECS env var: WebSol__Database__PromotionSecretName=secret-col-satelite-api_integracion_qa
Runtime → WebSolConnectionFactory.BuildAsync() → ISecretsService.GetSecretDatabaseAsync(name) → Secrets Manager
```

### Estado actual — `PuntosInvitado:ApiKey`

```
appsettings.json → "PuntosInvitado:ApiKey": ""  ← vacío en base
ECS task def → env var PuntosInvitado__ApiKey=<key>  ← MALO: cred en task def
DependencyInjection.cs → config["PuntosInvitado:ApiKey"] → InvalidOperationException si vacío
```

---

## Diseño

### Nuevo secret por ambiente

| Ambiente | Región | Secret Name |
|---|---|---|
| QA | us-west-2 (Oregon) | `secret-col-satelite-api_integracion-apikeys` |
| PROD | us-east-1 (Virginia) | `secret-col-satelite-api_integracion-apikeys-prod` |

> Naming según ADR-006 (LT Dany Flores) + ADR-007. El secret QA ya existe en Oregon.

### JSON del secret (estructura)

```json
{
  "PuntosInvitado__ApiKey": "<api-key-value>",
  "PuntosInvitado__BaseUrl": "<upstream-url>",
  "EtiquetasPromociones__BaseUrl": "<upstream-url>"
}
```

Convención `__` = separador de jerarquía ASP.NET Core → `Program.cs` lo convierte a `:` al inyectar en `IConfiguration`. Resultado:
- `builder.Configuration["PuntosInvitado:ApiKey"]`
- `builder.Configuration["PuntosInvitado:BaseUrl"]`
- `builder.Configuration["EtiquetasPromociones:BaseUrl"]`

URLs van en secret porque pueden cambiar por ambiente sin redeploy de imagen.

### Nuevo config key

En `appsettings.Production.json`:

```json
{
  "ExternalApiSecrets": {
    "SecretName": "secret-col-satelite-api_integracion-apikeys-prod"
  }
}
```

QA override vía ECS env var:
```
ExternalApiSecrets__SecretName=secret-col-satelite-api_integracion-apikeys
```

Local dev: `ExternalApiSecrets:SecretName` vacío → skip (no Secrets Manager en local).

---

## Cambios requeridos

### 1. `ISecretsService` — nuevo método

```csharp
// Shared.Abstractions/Interfaces/ISecretsService.cs
Task<Dictionary<string, string>> GetKeyValuePairsAsync(string secretName);
```

Retorna el JSON del secret deserializado como dict. Genérico — sirve para cualquier secret de tipo key-value.

### 2. `AwsSecretsService` — implementación

```csharp
public async Task<Dictionary<string, string>> GetKeyValuePairsAsync(string secretName)
{
    var secretString = await FetchSecretStringAsync(secretName);
    return JsonSerializer.Deserialize<Dictionary<string, string>>(secretString,
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidOperationException($"Secret '{secretName}' no tiene formato JSON key-value válido");
}
```

### 3. `Program.cs` — inyección al startup

Antes de `AddWebSolModule`:

```csharp
var extApiSecretName = builder.Configuration["ExternalApiSecrets:SecretName"];
if (!string.IsNullOrWhiteSpace(extApiSecretName))
{
    var smClient = new AmazonSecretsManagerClient(
        RegionEndpoint.GetBySystemName(
            Environment.GetEnvironmentVariable("AWS_REGION") ?? "us-east-1"));
    var tempService = new AwsSecretsService(smClient);
    var pairs = await tempService.GetKeyValuePairsAsync(extApiSecretName);
    foreach (var (key, value) in pairs)
        builder.Configuration[key.Replace("__", ":")] = value;
}
```

Resultado: `builder.Configuration["PuntosInvitado:ApiKey"]` tiene el valor real → `DependencyInjection.cs` lo lee normalmente, sin cambios.

### 4. `appsettings.Production.json` — sin BaseUrls (vienen del secret)

```json
{
  "ExternalApiSecrets": {
    "SecretName": "secret-col-satelite-api_integracion-apikeys-prod"
  },
  "EtiquetasPromociones": {
    "TimeoutSeconds": 5,
    "RetryCount": 1
  },
  "PuntosInvitado": {
    "TimeoutSeconds": 5,
    "RetryCount": 1
  },
  "Features": {
    "EnableEtiquetasInvitado": true,
    "EnablePuntosInvitado": true
  }
}
```

`BaseUrl` no va aquí — llega vía `GetKeyValuePairsAsync` desde el secret al startup.

### 5. `appsettings.json` (base/dev — fallback local)

URLs en base `appsettings.json` son fallback para desarrollo local (cuando `ExternalApiSecrets:SecretName` está vacío → no carga SM). En dev usar también User Secrets:

```bash
dotnet user-secrets set "PuntosInvitado:ApiKey" "<dev-key>" --project src/Api
```

---

## AWS — Pasos operativos

### Crear/actualizar secret QA (Oregon)

El secret QA ya existe (`secret-col-satelite-api_integracion-apikeys`, ARN: `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api_integracion-apikeys-l2zv6y`). Solo actualizar valor si key inválida:

```bash
aws secretsmanager put-secret-value \
  --secret-id "secret-col-satelite-api_integracion-apikeys" \
  --secret-string '{"PuntosInvitado__ApiKey":"<api-key-staging-valida>"}' \
  --region us-west-2 \
  --profile JackAcity
```

### Crear secret PROD (Virginia) — cuando URL PROD disponible

```bash
aws secretsmanager create-secret \
  --name "secret-col-satelite-api_integracion-apikeys-prod" \
  --description "External API keys for Col.Satelites.Integration — PROD (us-east-1)" \
  --secret-string '{"PuntosInvitado__ApiKey":"<api-key-prod>"}' \
  --region us-east-1 \
  --profile JackAcity
```

### IAM — ECS task role

El ECS task role `execution-role-col-satelite-api_integracion` necesita `secretsmanager:GetSecretValue` sobre el ARN QA (Angelo):

```
arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api_integracion-apikeys-l2zv6y
```

(Ver ADR-007 para detalle de responsabilidades: Angelo = IAM, Dany = task-def.)

---

## Flujo QA

```
1. Verificar/actualizar secret QA en Oregon (secret-col-satelite-api_integracion-apikeys)
2. Agregar env var en ECS QA: ExternalApiSecrets__SecretName=secret-col-satelite-api_integracion-apikeys
3. Angelo: GetSecretValue permission para execution role sobre ARN del secret QA
4. Build + push imagen QA
5. ECS task boot → Program.cs → GetKeyValuePairsAsync → PuntosInvitado:ApiKey inyectado
6. GET /api/websol/invitados/518356/puntos → 200 + data
```

---

## Out of scope

- Etiquetas no requiere cambio de secrets (`EtiquetasPromocionesClient` no tiene API key — upstream IP-filtered)
- Rotación automática del secret (no configurada en este sprint)
- Otros servicios externos futuros: agregarlos al mismo JSON del secret (`FuturoServicio__ApiKey`)

---

## Definición de Done

- [ ] `ISecretsService.GetKeyValuePairsAsync` implementado + testeado
- [ ] `Program.cs` inyecta external API keys al startup
- [ ] `appsettings.Production.json` actualizado (flags true, BaseUrls, ExternalApiSecrets)
- [ ] `appsettings.json` sin `PuntosInvitado:ApiKey` (o vacío explícitamente)
- [ ] Secret `secret-col-satelite-api_integracion-apikeys` (QA Oregon) con key válida
- [ ] ECS QA env var `ExternalApiSecrets__SecretName=secret-col-satelite-api_integracion-apikeys`
- [ ] IAM: execution role con `GetSecretValue` sobre ARN QA (Angelo)
- [ ] Tests pasan (ver test-plan)
- [ ] QA smoke: `GET /api/websol/invitados/518356/puntos` → 200
- [ ] QA smoke: `GET /api/websol/invitados/88/etiquetas` → 200
