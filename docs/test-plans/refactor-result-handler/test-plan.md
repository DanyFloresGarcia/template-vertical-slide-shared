# Test Spec: Refactor Result + IHandler + ApiResults

> Metodología: [Harness Engineering](https://martinfowler.com/articles/harness-engineering.html) (Fowler 2026)
> Spec: [spec-refactor-result-handler.md](../../specs/refactor-result-handler/spec-refactor-result-handler.md)

---

## Guide (Feedforward)

- Refactor cross-cutting → riesgo de regresión en endpoints existentes
- Tests de no-regresión: 4 endpoints actuales deben seguir respondiendo igual
- Tests nuevos: `ErrorKind` mapping + `ApiResults.From` + CT propagation

---

## Computational Sensors (Deterministas)

### Unit Tests — Result<T>

#### CT-RR-U01: Result.Success construye con IsSuccess=true, ErrorKind=None
- **Act:** `Result<int>.Success(42)`
- **Assert:**
  - `IsSuccess == true`
  - `IsFailure == false`
  - `Data == 42`
  - `ErrorKind == ErrorKind.None`
  - `Error == null`
- **Tipo:** Unit
- **Riesgo:** Alto — contrato base

#### CT-RR-U02: Result.Failure default ErrorKind = Unknown
- **Act:** `Result<int>.Failure("oops")`
- **Assert:**
  - `IsFailure == true`
  - `ErrorKind == ErrorKind.Unknown`
  - `Error == "oops"`
- **Tipo:** Unit

#### CT-RR-U03: Result.Failure con ErrorKind explícito
- **Act:** `Result<int>.Failure("upstream caido", ErrorKind.Upstream)`
- **Assert:**
  - `ErrorKind == ErrorKind.Upstream`
- **Tipo:** Unit
- **Riesgo:** Alto — discriminador 502

#### CT-RR-U04: Result no-genérico mismo comportamiento
- **Act:** `Result.Failure("validation fail", ErrorKind.Validation)`
- **Assert:**
  - `ErrorKind == ErrorKind.Validation`
  - `IsFailure == true`
- **Tipo:** Unit

### Unit Tests — ApiResults.From

#### CT-RR-A01: From(Success) → 200 con ApiResponse<T>
- **Arrange:** `Result<List<int>>.Success([1,2,3])`
- **Act:** `ApiResults.From(result)`
- **Assert:**
  - Status 200
  - Body es `ApiResponse<List<int>>` con Data == [1,2,3]
- **Tipo:** Unit

#### CT-RR-A02: From(Failure Validation) → 400
- **Arrange:** `Result<int>.Failure("idDetalle requerido", ErrorKind.Validation)`
- **Act:** `ApiResults.From(result)`
- **Assert:**
  - Status 400
  - Body es `ErrorResponse` con mensaje "idDetalle requerido"
- **Tipo:** Unit

#### CT-RR-A03: From(Failure Upstream) → 502 con mensaje genérico
- **Arrange:** `Result<int>.Failure("HTTP 500 from https://ext-api.acity.com.pe/...", ErrorKind.Upstream)`
- **Act:** `ApiResults.From(result)`
- **Assert:**
  - Status 502
  - Body NO contiene "ext-api.acity.com.pe"
  - Body contiene "Servicio upstream no disponible"
- **Tipo:** Unit
- **Riesgo:** CRITICAL — security boundary (no-leak)

#### CT-RR-A04: From(Failure NotFound) → 404
- **Arrange:** `Result<int>.Failure("invitado X no existe", ErrorKind.NotFound)`
- **Assert:** Status 404
- **Tipo:** Unit

#### CT-RR-A05: From(Failure Unknown) → 500 mensaje genérico
- **Arrange:** `Result<int>.Failure("anything")` (default ErrorKind.Unknown)
- **Assert:**
  - Status 500
  - Body es "Error interno"
- **Tipo:** Unit

### Unit Tests — IHandler CancellationToken

#### CT-RR-H01: Handler implementación recibe CT
- **Arrange:** mock handler captura CT en HandleAsync
- **Act:** `await handler.HandleAsync(req, cts.Token)`
- **Assert:** mock recibió mismo `CancellationToken`
- **Tipo:** Unit

#### CT-RR-H02: LoggingPipelineDecorator propaga CT
- **Arrange:** mock inner handler captura CT
- **Act:** `decorator.HandleAsync(req, cts.Token)`
- **Assert:** inner handler recibió mismo CT
- **Tipo:** Unit
- **Riesgo:** Alto — pipeline integrity

#### CT-RR-H03: Backwards compat — call sin CT funciona
- **Act:** `await handler.HandleAsync(req)` (sin CT)
- **Assert:** completa OK con `CancellationToken.None`
- **Tipo:** Unit
- **Riesgo:** Alto — no-break callers existentes (Lambda, tests)

### Integration Tests — No-regresión endpoints existentes

#### CT-RR-I01: GetEjecutivosCartera mismo response post-refactor
- **Act:** `GET /api/websol/ejecutivos-cartera`
- **Assert:**
  - Status 200
  - Body shape igual a baseline pre-refactor
  - `ApiResponse<List<EjecutivoDto>>` envelope intacto
- **Tipo:** Integration
- **Riesgo:** Alto — regression

#### CT-RR-I02: GetLoteriaAcumulacion mismo response post-refactor
- **Act:** `GET /api/reportes/loteria/acumulacion?idDetalle=1153`
- **Assert:** Status 200, envelope intacto
- **Tipo:** Integration

#### CT-RR-I03: GetLoteriaAcumulacion sin idDetalle → 400 sigue funcionando
- **Act:** `GET /api/reportes/loteria/acumulacion`
- **Assert:** Status 400, mensaje "El parámetro 'idDetalle' es requerido."
- **Tipo:** Integration

#### CT-RR-I04: GetSorteoAcumulacion no-regresión
- **Act:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150`
- **Assert:** Status 200, envelope intacto
- **Tipo:** Integration

#### CT-RR-I05: GetSorteoResultado no-regresión
- **Act:** `GET /api/reportes/sorteo/resultado`
- **Assert:** Status 200, envelope intacto
- **Tipo:** Integration

#### CT-RR-I06: GetLoteriaResultado no-regresión
- **Act:** `GET /api/reportes/loteria/resultado`
- **Assert:** Status 200, envelope intacto
- **Tipo:** Integration

---

## Behaviour Harness

### BH-RR-01: Compatibilidad ErrorKind default
- Verificar que código que usa `Result.Failure("x")` sin kind sigue retornando 500 (kind=Unknown)
- No-break para callers existentes

### BH-RR-02: ApiResults nunca filtra error.Error en Upstream
- Audit code review: `MapError(Upstream, _)` siempre retorna mensaje constante
- Test CT-RR-A03 lo valida computacionalmente

### BH-RR-03: Build limpio post-refactor
- `dotnet build` sin warnings nuevos
- `dotnet test` todos pasan (incluyendo tests existentes)

---

## Deterministic Checkpoints

| # | Gate | Bloquea avance si falla |
|---|------|------------------------|
| 1 | CT-RR-U03 (ErrorKind explicit) | Sí — discriminador core |
| 2 | CT-RR-A03 (502 no-leak) | Sí — CRITICAL security |
| 3 | CT-RR-H02 (decorator propagation) | Sí — pipeline integrity |
| 4 | CT-RR-I01..I06 (no-regresión) | Sí — endpoints existentes |
| 5 | BH-RR-03 (build verde) | Sí — gate de avance |

---

## Risk Tiering

| Riesgo | Tests |
|--------|-------|
| **Crítico** | CT-RR-A03 (no-leak), CT-RR-I01..I06 (regresión) |
| **Alto** | CT-RR-U01..U03, CT-RR-H01..H03 |
| **Medio** | CT-RR-A01, CT-RR-A02, CT-RR-A04 |
| **Bajo** | CT-RR-U04, CT-RR-A05 |

---

## Fases TDD

| Fase | Acción | Estado |
|---|---|---|
| 1 | RED: tests Result<T> + ErrorKind (CT-RR-U01..U04) | ⏳ |
| 2 | GREEN: Result.cs ya editado — verificar tests pasan | ⏳ |
| 3 | RED: tests IHandler CT propagation (CT-RR-H01..H03) | ⏳ |
| 4 | GREEN: IHandler.cs + LoggingPipelineDecorator ya editados — verificar | ⏳ |
| 5 | RED: tests ApiResults.From (CT-RR-A01..A05) | ⏳ |
| 6 | GREEN: crear `src/Api/Common/ApiResults.cs` | ⏳ |
| 7 | RED: tests no-regresión integration (CT-RR-I01..I06) — ya existen, deben seguir verdes | ⏳ |
| 8 | GREEN: refactor `WebSolEndpoints.cs` 4 sites usar `ApiResults.From` | ⏳ |
| 9 | Build + run tests existentes | ⏳ |
