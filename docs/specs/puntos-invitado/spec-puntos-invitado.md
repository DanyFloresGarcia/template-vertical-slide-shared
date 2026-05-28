# Feature: Puntos por Invitado

## Qué
Endpoint proxy que retorna el histórico completo de puntos acumulados de un invitado, consumiendo upstream `staging/points` (AWS API Gateway externo). Sin rango de fechas — upstream retorna todas las fechas con registros.

## Por qué
Necesidad de exponer consulta de puntos a través del API Satélites con contrato estable, validación, resiliencia y aislamiento de credenciales (`x-api-key` upstream nunca expuesta al cliente). Mismo patrón que `etiquetas-invitado`.

---

## Endpoint

`GET /api/websol/invitados/{id:int}/puntos`

**Estado:** ✅ Implementado

---

## Input

| Param | Tipo | Requerido | Validación | Comportamiento |
|-------|------|-----------|------------|----------------|
| `id` | int (route) | sí | `{id:int}` route constraint + `id >= 0` | No-int u overflow → 404 (no matchea route); negativo → 400 |

Notas:
- `id` se serializa a `playerId` upstream (upstream lo trata como string).
- Sin params de fecha — upstream retorna todas las fechas con registros (confirmado Maycol 2026-05-04).

---

## Upstream

**Base URL (config por ambiente):**

| Ambiente | URL |
|---|---|
| Staging | `https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging` |
| Prod | TBD |

**Endpoint upstream:** `GET {BaseUrl}/points?playerId={id}`

**Headers requeridos:**
- `x-api-key: <SECRET>` — clave AWS API Gateway

**Auth:** ninguna en nuestro endpoint (mismo modelo que etiquetas). Upstream usa API key.

**Response upstream (envelope propio):**

```json
{
  "success": true,
  "data": {
    "playerId": "518356",
    "totalPoints": 1298.43,
    "detailsPoints": [
      { "totalPoints": 450.00, "date": "2026-02-15" },
      { "totalPoints": 848.43, "date": "2026-03-01" }
    ]
  }
}
```

**Shape `detailsPoints[i]` confirmada (Maycol 2026-05-04):**
- `totalPoints` — `decimal?`
- `date` — `string?` formato `yyyy-MM-dd`

**Errores upstream observados (curl QA staging):**

| Caso | Response | Status |
|---|---|---|
| OK con data | `{"success":true,"data":{"playerId":"...","totalPoints":X,"detailsPoints":[...]}}` | 200 |
| OK con data vacía | `{"success":true,"data":{"playerId":"...","totalPoints":0,"detailsPoints":[]}}` | 200 |
| Sin `playerId` | `{"success":false,"error":"playerId is required"}` | 400 |
| Sin `x-api-key` | `{"success":false,"error":"Error interno del servidor"}` | 500 |
| `playerId` no existe | `{"success":false,"error":"Error interno del servidor"}` | 500 |

---

## Response DTO (nuestro)

```csharp
public sealed record PuntosInvitadoResponse(
    int IdJugador,
    decimal TotalPuntos,
    IReadOnlyList<DetallePuntoItem> DetallesPuntos);

public sealed record DetallePuntoItem(
    string? Fecha,
    decimal? TotalPuntos);
```

**Shape `DetallePuntoItem` confirmada** (Maycol 2026-05-04): `{date, totalPoints}`. Campos nullable defensivos — upstream los documenta como opcionales.

Envelope: `ApiResponse<PuntosInvitadoResponse>` (success). En failure: `ErrorResponse` con status mapeado por `ApiResults.From`. Detalle real (URL, status code upstream, retry count, api-key) **solo en logs server-side**.

---

## Comportamiento (mapping upstream → nuestro)

| Caso upstream | Nuestra respuesta |
|---|---|
| `200` + `data.detailsPoints=[]` + `success=true` | `200` + `data` con array vacío + `totalPuntos: 0` |
| `200` + `data.detailsPoints=[items]` | `200` + `data` con items |
| `200` + `success=false` | `502 Bad Gateway` |
| `4xx` upstream (ej 400) | `502 Bad Gateway` |
| `5xx` / timeout / network error | `502 Bad Gateway` |
| `Polly.Timeout.TimeoutRejectedException` (timeout total resilience pipeline) | `502 Bad Gateway` (no debe escapar como 500) |
| Cliente envía `id < 0` | `400 Bad Request` |
| Cliente envía `id` no-int u overflow int32 | `404 Not Found` (route constraint) |

**Justificación 502:** encapsulamos comportamiento upstream. No exponemos status codes internos ni `x-api-key` ni URL upstream. Cliente recibe contrato estable.

---

## Arquitectura

### Vertical Slice
```
src/Modules/WebSol/Features/GetPuntosInvitado/
├── GetPuntosInvitadoQuery.cs       # record + Item DTO + Response
├── GetPuntosInvitadoHandler.cs     # IHandler<Query, Result<Response>>
```

### Cliente HTTP
```
src/Modules/WebSol/Infrastructure/External/PuntosInvitado/
├── IPuntosInvitadoClient.cs       # interface
├── PuntosInvitadoClient.cs        # impl HttpClient typed
├── PuntosInvitadoOptions.cs       # IOptions config
└── UpstreamDtos.cs                # internal sealed records — NO se exponen fuera del cliente
```

### Config

```json
"PuntosInvitado": {
  "BaseUrl": "https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging",
  "ApiKey": "",
  "TimeoutSeconds": 5,
  "RetryCount": 1
}
```

**Manejo de `ApiKey` (CRITICO):**
- **NUNCA** commitear `ApiKey` con valor real en `appsettings.json` ni `appsettings.Development.json`.
- Dev local: `dotnet user-secrets` o variable entorno `PuntosInvitado__ApiKey`.
- QA / Prod: AWS Secrets Manager (mismo patron que DB connection strings) o variable entorno via task-definition ECS.
- Validar al startup: si `ApiKey` vacio, `throw InvalidOperationException` (fail-fast).

### Resiliencia (`Microsoft.Extensions.Http.Resilience`)
- `AddStandardResilienceHandler()`
- Override: `AttemptTimeout = 5s`, `Retry.MaxRetryAttempts = 1`
- Retry solo en `5xx` o `HttpRequestException`/timeout (no en `4xx`)
- Backoff: exponencial default

### DI Registration

```csharp
var puntosBaseUrl = config[$"{PuntosInvitadoOptions.SectionName}:BaseUrl"];
var puntosApiKey  = config[$"{PuntosInvitadoOptions.SectionName}:ApiKey"];
if (string.IsNullOrWhiteSpace(puntosBaseUrl))
    throw new InvalidOperationException("PuntosInvitado:BaseUrl is required.");
if (string.IsNullOrWhiteSpace(puntosApiKey))
    throw new InvalidOperationException("PuntosInvitado:ApiKey is required (use user-secrets / Secrets Manager).");

services.Configure<PuntosInvitadoOptions>(config.GetSection(PuntosInvitadoOptions.SectionName));
services.AddHttpClient<IPuntosInvitadoClient, PuntosInvitadoClient>()
    .AddStandardResilienceHandler(opts =>
    {
        opts.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        opts.Retry.MaxRetryAttempts = 1;
    });
services.AddScoped<GetPuntosInvitadoHandler>();
```

Solo en branch `!isWorker` (handler API).

### Endpoint extension method
`src/Api/Endpoints/WebSolEndpoints.cs`, dentro del grupo `WebSol Invitados`:
```csharp
invitados.MapGet("/invitados/{id:int}/puntos", async (
    int id,
    GetPuntosInvitadoHandler handler,
    CancellationToken ct) => { ... })
    .WithTags("WebSol Invitados");
```

---

## Fuera de scope

- Cache (futuro si latencia upstream alta)
- Paginación (upstream no soporta)
- POST/batch de jugadores (no solicitado)
- Auth en nuestro endpoint (no requerida actualmente)

## Documentación relacionada

| Doc | Propósito |
|-----|-----------|
| [`../../test-plans/puntos-invitado/test-plan.md`](../../test-plans/puntos-invitado/test-plan.md) | Plan tests (unit + integration + contract) |
