# Test Spec: Etiquetas Invitado

> Metodología: [Harness Engineering](https://martinfowler.com/articles/harness-engineering.html) (Fowler 2026)
> Feature spec: [spec-etiquetas-invitado.md](../../specs/etiquetas-invitado/spec-etiquetas-invitado.md)

---

## Guide (Feedforward)

- Spec define contrato: input `id` int >= 0, response `EtiquetasInvitadoResponse`
- Upstream: `GET {BaseUrl}/api/v1/invitados/{id}/etiquetas` siempre `200` con envelope propio
- Upstream returns `4xx` solo en overflow int32 → no debería pasar si validamos `{id:int}` route constraint
- Polly: 1 retry en `5xx`/timeout, no en `4xx`
- Mapping: `502 Bad Gateway` para cualquier falla upstream

---

## Computational Sensors (Deterministas)

### Unit Tests — Handler

#### CT-EI-U01: Handler retorna OK con response upstream válido
- **Arrange:** mock `IEtiquetasPromocionesClient` retorna upstream payload válido (id=88, 9 etiquetas)
- **Act:** `handler.HandleAsync(new GetEtiquetasInvitadoQuery(88))`
- **Assert:**
  - `Result.IsSuccess == true`
  - `Result.Value.IdJugadorUnificado == 88`
  - `Result.Value.EtiquetasPromociones.Count == 9`
  - Mapping de campos correcto (idPromocion, etiquetaHtml, etc.)
- **Tipo:** Unit
- **Riesgo:** Alto — core mapping

#### CT-EI-U02: Handler retorna OK con array vacío
- **Arrange:** mock cliente retorna upstream con `etiquetasPromociones: []`
- **Act:** invoke handler
- **Assert:**
  - `Result.IsSuccess == true`
  - `Result.Value.EtiquetasPromociones` es array vacío
- **Tipo:** Unit

#### CT-EI-U03: Handler retorna Failure cuando cliente lanza HttpRequestException
- **Arrange:** mock cliente lanza `HttpRequestException`
- **Act:** invoke handler
- **Assert:**
  - `Result.IsFailure == true`
  - `Result.Error` contiene mensaje upstream falló
- **Tipo:** Unit
- **Riesgo:** Alto — fail path

#### CT-EI-U04: Handler retorna Failure cuando upstream success=false
- **Arrange:** mock cliente retorna envelope con `success=false`
- **Act:** invoke handler
- **Assert:**
  - `Result.IsFailure == true`
- **Tipo:** Unit

#### CT-EI-U05: Handler retorna Failure en TaskCanceledException (timeout)
- **Arrange:** mock cliente lanza `TaskCanceledException`
- **Assert:** `Result.IsFailure == true`
- **Tipo:** Unit

#### CT-EI-U06: Handler propaga CancellationToken al cliente
- **Arrange:** `CancellationTokenSource` cancelado, mock cliente verifica `ct.IsCancellationRequested == true`
- **Act:** `handler.HandleAsync(query, cts.Token)`
- **Assert:**
  - mock cliente recibe el mismo `CancellationToken`
  - Result.IsFailure (cancelled)
- **Tipo:** Unit
- **Riesgo:** Alto — cooperative cancellation

### Unit Tests — Cliente HTTP (Polly)

#### CT-EI-C01: Cliente reintenta 1x en HTTP 500
- **Arrange:** `HttpMessageHandler` mock retorna `500` la 1ra vez, `200` la 2da
- **Act:** invocar `client.GetEtiquetasAsync(88)`
- **Assert:**
  - Llamadas al handler == 2
  - Resultado final == OK
- **Tipo:** Unit
- **Riesgo:** Alto — comportamiento Polly

#### CT-EI-C02: Cliente NO reintenta en HTTP 400
- **Arrange:** mock handler retorna `400`
- **Act:** invocar
- **Assert:**
  - Llamadas == 1
  - Lanza/retorna error
- **Tipo:** Unit

#### CT-EI-C03: Cliente reintenta en timeout
- **Arrange:** mock handler delay > timeout config
- **Assert:** llamadas == 2 (1 original + 1 retry)
- **Tipo:** Unit

### Integration Tests — Endpoint

#### CT-EI-I01: Endpoint 200 con upstream válido
- **Arrange:** `WebApplicationFactory` con mock `IEtiquetasPromocionesClient`
- **Act:** `GET /api/websol/invitados/88/etiquetas`
- **Assert:**
  - Status 200
  - Body matches `ApiResponse<EtiquetasInvitadoResponse>`
  - `success == true`
  - `data.idJugadorUnificado == 88`
- **Tipo:** Integration

#### CT-EI-I02: Endpoint 502 cuando upstream falla
- **Arrange:** mock cliente lanza `HttpRequestException`
- **Act:** `GET /api/websol/invitados/88/etiquetas`
- **Assert:**
  - Status 502
  - Body es `ErrorResponse` con mensaje claro
- **Tipo:** Integration
- **Riesgo:** Alto — encapsulación upstream

#### CT-EI-I03: Endpoint 400 cuando id < 0
- **Act:** `GET /api/websol/invitados/-5/etiquetas`
- **Assert:**
  - Status 400
  - Body indica id inválido
- **Tipo:** Integration

#### CT-EI-I04: Endpoint 404 cuando id no es int
- **Act:** `GET /api/websol/invitados/abc/etiquetas`
- **Assert:** Status 404 (route constraint)
- **Tipo:** Integration

#### CT-EI-I05: Endpoint 404 cuando id excede int32
- **Act:** `GET /api/websol/invitados/433443564645454/etiquetas`
- **Assert:** Status 404 (route constraint `:int`)
- **Tipo:** Integration

#### CT-EI-I06: Envelope shape
- **Assert:** Body tiene exactamente `data`, `success`, `message`. Sin keys extra.
- **Tipo:** Contract
- **Riesgo:** Alto — contrato público

#### CT-EI-I07: 502 ErrorResponse no leak upstream
- **Arrange:** mock cliente lanza `HttpRequestException("upstream 500 from https://ext-api.acity.com.pe/...")`
- **Act:** `GET /api/websol/invitados/88/etiquetas`
- **Assert:**
  - Status 502
  - Body NO contiene "ext-api.acity.com.pe"
  - Body NO contiene stack trace
  - Body mensaje genérico tipo "Upstream no disponible"
- **Tipo:** Integration
- **Riesgo:** CRITICAL — security boundary

---

## Inferential Sensors (No-deterministas)

### IN-EI-01: Smoke test contra upstream real
- En entorno con conectividad: invocar endpoint con `id=88`, verificar que data llega
- No automatizado — manual via Scalar UI

### IN-EI-02: Validar etiquetaHTML preservado intacto
- HTML upstream tiene caracteres especiales (`\r\n`, comillas escapadas)
- Verificar visualmente que round-trip JSON no rompe HTML

---

## Behaviour Harness

### BH-EI-01: Contrato spec ↔ implementación
- Verificar DTO `EtiquetaPromocionItem` matchea campos upstream
- `IdParticipante` es `long` (no `int`)
- `EtiquetaHtml` se mapea desde upstream `etiquetaHTML` (case)

### BH-EI-02: Config por ambiente
- Verificar que `appsettings.{Environment}.json` tiene `EtiquetasPromociones:BaseUrl`
- En tests integration: BaseUrl puede ser dummy (cliente mockeado)

### BH-EI-03: No-leak upstream errors
- Cuando upstream falla, `ErrorResponse` no debe contener URL upstream, stack trace, ni detalle interno
- Solo mensaje genérico "Upstream no disponible"

---

## Deterministic Checkpoints

| # | Gate | Bloquea avance si falla |
|---|------|------------------------|
| 1 | CT-EI-U01 (mapping core) | Sí — funcionalidad core |
| 2 | CT-EI-U03 (fail path) | Sí — manejo errores |
| 3 | CT-EI-C01 (retry Polly) | Sí — resiliencia |
| 4 | CT-EI-I01 (happy path E2E) | Sí — contrato |
| 5 | CT-EI-I02 (502 mapping) | Sí — encapsulación |
| 6 | CT-EI-I06 (envelope shape) | Sí — contrato público |
| 7 | CT-EI-I07 + BH-EI-03 (no-leak upstream) | Sí — security boundary |

---

## Risk Tiering

| Riesgo | Tests |
|--------|-------|
| **Alto** | CT-EI-U01, CT-EI-U03, CT-EI-C01, CT-EI-I02, CT-EI-I06, BH-EI-03 |
| **Medio** | CT-EI-U02, CT-EI-U04/U05, CT-EI-C02/C03, CT-EI-I01, CT-EI-I03 |
| **Bajo** | CT-EI-I04/I05 (route constraint nativo ASP.NET) |

---

## Fases TDD

| Fase | Acción | Estado |
|---|---|---|
| 1 | RED: escribir tests CT-EI-U01..U06 (handler) | ✅ `GetEtiquetasInvitadoHandlerTests.cs` |
| 2 | GREEN: implementar `GetEtiquetasInvitadoHandler` + `IEtiquetasPromocionesClient` interface | ✅ 6/6 tests GREEN |
| 3 | RED: escribir tests CT-EI-C01..C03 (Polly) | ✅ `EtiquetasPromocionesClientTests.cs` (Skip awaiting impl) |
| 4 | GREEN: implementar `EtiquetasPromocionesClient` con Polly | ✅ 3/3 tests GREEN |
| 5 | RED: escribir tests CT-EI-I01..I07 (endpoint) | ✅ 7/7 tests GREEN |
| 6 | GREEN: registrar endpoint en `WebSolEndpoints.cs` + DI | ✅ endpoint + DI wired |
| 7 | REFACTOR: revisar mapping, naming, extraer helpers si necesario | ✅ sealed, UpstreamResponseException, BaseUrl guard |
| 8 | Verificar cobertura ≥ 80% en módulo nuevo | ✅ handler 100%, client 92% líneas |
