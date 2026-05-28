# Feature: Etiquetas de Promociones por Invitado

## Qué
Endpoint proxy que retorna etiquetas de promociones de un invitado, consumiendo upstream `api-promociones-web`.

## Por qué
Tarea Dev CRM ATLANTIC — Etiquetado: el API Satélites debe exponer funcionalidad de etiquetado proxy al API de Promociones Web. Replica patrón usado por Dany en componente similar.

---

## Endpoint

`GET /api/websol/invitados/{id}/etiquetas`

**Estado:** 🚧 En desarrollo

---

## Input

| Param | Tipo | Requerido | Validación | Comportamiento |
|-------|------|-----------|------------|----------------|
| `id` | int (route) | sí | `{id:int}` route constraint + `id >= 0` | No-int o overflow → 404 (route no matchea); negativo → 400 |

Nota: upstream acepta `id=0` y `id=-1` con 200, pero validamos `>= 0` defensivamente. `00088` (con padding) no necesario; pasamos int tal cual al upstream.

---

## Upstream

**Base URL (config por ambiente):**

| Ambiente | URL |
|---|---|
| Dev / QA | `https://ext-api.acity.com.pe/api-promociones-web` |
| Prod | TBD (sobreescribir si distinto) |

**Endpoint upstream:** `GET {BaseUrl}/api/v1/invitados/{id}/etiquetas`

**Headers:** `accept: application/json` (upstream también acepta `text/plain`).

**Auth:** ninguna (endpoint abierto / filtra IP).

**Response upstream (envelope propio):**

```json
{
  "status": 200,
  "success": true,
  "message": null,
  "errors": null,
  "data": {
    "idJugadorUnificado": 88,
    "etiquetasPromociones": [
      {
        "idPromocion": 17,
        "idEjecucionSegmento": 1227,
        "idParticipante": 0,
        "tipoEtiqueta": "Último Final",
        "etiqueta": "...",
        "etiquetaHTML": "<div...>",
        "nombrePromocion": null
      }
    ]
  }
}
```

---

## Response DTO (nuestro)

```csharp
public sealed record EtiquetasInvitadoResponse(
    int IdJugadorUnificado,
    IReadOnlyList<EtiquetaPromocionItem> EtiquetasPromociones);

public sealed record EtiquetaPromocionItem(
    int IdPromocion,
    int IdEjecucionSegmento,
    long IdParticipante,
    string TipoEtiqueta,
    string Etiqueta,
    string EtiquetaHtml,
    string? NombrePromocion);
```

`IdParticipante` → `long` (vistos `228941094`, `234358021` — `long` previene overflow).

Envelope: `ApiResponse<EtiquetasInvitadoResponse>` (success). En failure: `ErrorResponse` con status 502 y mensaje generico "Upstream no disponible". Detalle real (URL, status code upstream, retry count) solo en logs server-side. Correlation-id como bridge cliente↔logs.

---

## Comportamiento (mapping upstream → nuestro)

| Caso upstream | Nuestra respuesta |
|---|---|
| `200` + `data.etiquetasPromociones=[]` | `200` + `data` con array vacío |
| `200` + `data.etiquetasPromociones=[items]` | `200` + `data` con items |
| `200` + `success=false` | `502 Bad Gateway` |
| `4xx` upstream | `502 Bad Gateway` |
| `5xx` / timeout / network error | `502 Bad Gateway` |
| Cliente envía `id < 0` (validación) | `400 Bad Request` |
| Cliente envía `id` no-int o overflow int32 | `404 Not Found` (route constraint) |

**Justificación 502:** encapsulamos comportamiento upstream. No exponemos status codes internos. Cliente recibe contrato estable.

---

## Arquitectura

### Vertical Slice
```
src/Modules/WebSol/Features/GetEtiquetasInvitado/
├── GetEtiquetasInvitadoQuery.cs       # record + Item DTO + Response
├── GetEtiquetasInvitadoHandler.cs     # IHandler<Query, Result<Response>>
```

### Cliente HTTP
```
src/Modules/WebSol/Infrastructure/External/EtiquetasPromociones/
├── IEtiquetasPromocionesClient.cs       # interface
├── EtiquetasPromocionesClient.cs        # impl HttpClient typed
├── EtiquetasPromocionesOptions.cs       # IOptions config
└── UpstreamDtos.cs                      # internal sealed records — NO se exponen fuera del cliente
```

### Config

```json
"EtiquetasPromociones": {
  "BaseUrl": "https://ext-api.acity.com.pe/api-promociones-web",
  "TimeoutSeconds": 5,
  "RetryCount": 1
}
```

### Resiliencia (`Microsoft.Extensions.Http.Resilience`)
- Usar `AddStandardResilienceHandler()` (oficial MS .NET 9+)
- Override: `AttemptTimeout = 5s`, `Retry.MaxRetryAttempts = 1`
- Retry solo en `5xx` o `HttpRequestException`/timeout (no en `4xx`)
- Backoff: exponencial default

### DI Registration
```csharp
services.Configure<EtiquetasPromocionesOptions>(config.GetSection("EtiquetasPromociones"));
services.AddHttpClient<IEtiquetasPromocionesClient, EtiquetasPromocionesClient>()
    .AddStandardResilienceHandler(opts =>
    {
        opts.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        opts.Retry.MaxRetryAttempts = 1;
    });
services.AddScoped<GetEtiquetasInvitadoHandler>();
```

Solo en branch `!isWorker` (handler API).

### Endpoint extension method
`src/Api/Endpoints/WebSolEndpoints.cs` agregar:
```csharp
group.MapGet("/invitados/{id:int}/etiquetas", GetEtiquetasInvitadoAsync)
     .WithTags("WebSol Invitados");
```

---

## Fuera de scope

- Cache (futuro si latencia upstream incomoda)
- Auth en upstream (no requerida actualmente)
- Endpoint POST/batch (no solicitado)
- Transformaciones de `etiquetaHTML` (pasamos tal cual)

## Documentación relacionada

| Doc | Propósito |
|-----|-----------|
| [`../../test-plans/etiquetas-invitado/test-plan.md`](../../test-plans/etiquetas-invitado/test-plan.md) | Plan tests (unit + integration + contract) |
| [`../../test-plans/etiquetas-invitado/handoff-qa.md`](../../test-plans/etiquetas-invitado/handoff-qa.md) | Handoff QA — casos, criterios, batch Runner, soporte |
| [`../../test-plans/etiquetas-invitado/ids-qa.csv`](../../test-plans/etiquetas-invitado/ids-qa.csv) | Data file Postman Runner para batch IDs |
| [`plan-entrega-qa.md`](plan-entrega-qa.md) | Plan ejecución 9 fases entrega |
| [`../deploy/postman-col-satelites-qa-rest-api-v3.json`](../deploy/postman-col-satelites-qa-rest-api-v3.json) | Collection Postman v3 con tests automáticos embebidos |
