# Refactor: Result<T> ErrorKind + IHandler CancellationToken + ApiResults helper

## Qué
Refactor cross-cutting en `Shared.Abstractions` y `Api.Common` para soportar:
1. Discriminación de tipos de error en `Result<T>` via enum `ErrorKind`
2. Propagación de `CancellationToken` en `IHandler<TReq,TRes>`
3. Helper `ApiResults.From(result)` para mapear `Result<T>` → `IResult` HTTP con status code correcto

## Por qué
Architect review feature `GetEtiquetasInvitado` levantó 3 issues críticos:

| Issue | Síntoma | Bloquea |
|---|---|---|
| Sin `ErrorKind` en `Result<T>` | Endpoint no distingue Validation vs Upstream → siempre 400 | Mapping 502 limpio |
| `IHandler` sin CT | HTTP proxy + Polly + cliente abandona = thread waste | Cooperative cancellation |
| Endpoints repiten `Result.IsSuccess ? Ok : BadRequest` | 4 sites duplicados, divergencia futura segura | DRY, mapping 502 |

Refactor habilita feature etiquetas-invitado **y** mejora calidad cross-feature.

---

## Scope

### Archivos modificados

| Archivo | Cambio |
|---|---|
| `src/Shared/Shared.Abstractions/Models/Result.cs` | Agregar enum `ErrorKind` + parameter en `Failure(string, ErrorKind)` |
| `src/Shared/Shared.Abstractions/Interfaces/IHandler.cs` | Agregar `CancellationToken ct = default` a firma |
| `src/Modules/WebSol/Pipelines/LoggingPipelineDecorator.cs` | Propagar CT a inner handler |
| `src/Modules/WebSol/Features/*/Handler.cs` (5 handlers) | Agregar CT param a firma |
| `src/Api/Common/ApiResults.cs` (NUEVO) | Helper estático mapping Result → IResult |
| `src/Api/Endpoints/WebSolEndpoints.cs` | Refactor 4 endpoints usar `ApiResults.From(result)` |

### Archivos NO modificados
- `src/Workers/ETL.Lambda/*` (Lambda llama `HandleAsync(cmd)` sin CT — funciona porque CT default)
- Tests existentes (signature compatible — CT default)

### Compatibilidad
**Additive, no breaking:**
- `ErrorKind` default `None` → código existente que usa `Result.Failure(error)` no rompe
- `CancellationToken ct = default` → callers existentes sin CT siguen funcionando
- `ApiResults.From` es helper nuevo, no remplaza existente

**Conflicto merge previsto:** `IngestDataHandler.cs` toca rama `feature/etl-labels-crm`. Resolución manual: 1 línea de firma.

---

## Diseño

### 1. `Result<T>` con `ErrorKind`

```csharp
public enum ErrorKind
{
    None = 0,
    Validation = 1,   // 400 — input cliente inválido
    NotFound = 2,     // 404 — recurso no existe
    Upstream = 3,     // 502 — falla dependencia externa
    Cancelled = 4,    // 499 (cliente abandonó) o sin response
    Unknown = 99      // 500 — fallback genérico
}

public record Result<T>(bool IsSuccess, T? Data = default, string? Error = null, ErrorKind ErrorKind = ErrorKind.None)
{
    public bool IsFailure => !IsSuccess;
    public static Result<T> Success(T data) => new(true, data);
    public static Result<T> Failure(string error, ErrorKind kind = ErrorKind.Unknown) => new(false, default, error, kind);
}
```

### 2. `IHandler` con `CancellationToken`

```csharp
public interface IHandler<TRequest, TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken = default);
}
```

### 3. `ApiResults.From` helper

```csharp
namespace Api.Common;

public static class ApiResults
{
    public static IResult From<T>(Result<T> result, Func<T, object>? successMap = null)
    {
        if (result.IsSuccess)
            return Results.Ok(successMap is null
                ? new ApiResponse<T>(result.Data!)
                : successMap(result.Data!));

        var (status, message) = MapError(result.ErrorKind, result.Error);
        return Results.Json(new ErrorResponse(message), statusCode: status);
    }

    private static (int Status, string Message) MapError(ErrorKind kind, string? error) => kind switch
    {
        ErrorKind.Validation => (400, error ?? "Solicitud invalida"),
        ErrorKind.NotFound   => (404, error ?? "Recurso no encontrado"),
        ErrorKind.Upstream   => (502, "Servicio upstream no disponible"),  // Mensaje generico — no leak
        ErrorKind.Cancelled  => (499, "Solicitud cancelada"),
        _                    => (500, "Error interno")
    };
}
```

**Importante:** mensaje upstream **siempre genérico** — `result.Error` (que puede contener URL, status upstream, etc.) NO se filtra al cliente. Sólo logs server-side.

---

## Migración endpoints existentes

Patrón actual (4 sites en `WebSolEndpoints.cs`):
```csharp
return result.IsSuccess
    ? Results.Ok(new ApiResponse<List<X>>(result.Data!))
    : Results.BadRequest(result.Error);
```

Patrón nuevo:
```csharp
return ApiResults.From(result);
```

**Comportamiento equivalente:** handlers actuales usan `Result.Failure(error)` sin kind → default `Unknown` → 500. Pero handlers actuales **no fallan** (siempre `Success`). Refactor no cambia comportamiento observable.

---

## Fuera de scope

- Cambiar Lambda call sites (CT default funciona)
- Cambiar `IngestDataHandler` para que use Cancelled kind (ETL no necesita)
- Mappear handlers existentes a `ErrorKind.Validation` (los handlers actuales ya validan en endpoints, no en handlers — refactor futuro si necesario)
- `ProblemDetails` RFC 7807 (futuro)
