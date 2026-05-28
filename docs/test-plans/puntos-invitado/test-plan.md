# Test Plan — Puntos por Invitado

Spec: [`../../specs/puntos-invitado/spec-puntos-invitado.md`](../../specs/puntos-invitado/spec-puntos-invitado.md)

---

## Estrategia

Mismo patrón que `etiquetas-invitado`:

1. **Unit tests** del handler — Moq sobre `IPuntosInvitadoClient`. Foco: mapping success/failure + propagación de `CancellationToken`.
2. **Integration tests** del endpoint — `WebApplicationFactory<Program>` + mock de `IPuntosInvitadoClient` en DI. Foco: HTTP status codes, envelope shape, route constraints, no-leak de credenciales.
3. **Contract test manual** — Postman/curl contra staging real. Foco: shape `detailsPoints` cuando hay data real.

Mocking del **HTTP** (no del cliente) queda fuera de scope inicial — se cubre al cubrir el cliente con un test contractual cuando se confirme la shape real de items.

---

## Fases

| Fase | Estado | Cobertura |
|------|--------|-----------|
| F1 — Tests RED | ✅ | Handler + endpoint definidos como contrato |
| F2 — Implementación GREEN | ✅ | Cliente + handler + endpoint + DI |
| F3 — Build + tests verde | ✅ | 7 unit + 6 integration PASS |
| F4 — Contract test staging | ✅ | Shape confirmada Maycol 2026-05-04. Upstream error interno en staging (no nuestro bug) |
| F5 — Postman + handoff QA | ⏳ | Embed en collection `v3` (post-commit) |

---

## Tabla de tests

### Unit (handler)

| ID | Test | Caso | Estado |
|----|------|------|--------|
| CT-PI-U01 | `HandleAsync_ReturnsSuccess_WhenClientReturnsValidResponse` | Cliente retorna response con items | ✅ |
| CT-PI-U02 | `HandleAsync_ReturnsSuccess_WhenClientReturnsEmptyDetalles` | Cliente retorna `detallesPuntos=[]` + `totalPuntos=0` | ✅ |
| CT-PI-U03 | `HandleAsync_ReturnsFailure_WhenClientThrowsHttpRequestException` | Network error o 5xx → `ErrorKind.Upstream` | ✅ |
| CT-PI-U04 | `HandleAsync_ReturnsFailure_WhenClientIndicatesUpstreamSuccessFalse` | `UpstreamResponseException` → `ErrorKind.Upstream` | ✅ |
| CT-PI-U05 | `HandleAsync_ReturnsFailureUpstream_WhenClientThrowsTaskCanceledExceptionWithoutTokenCancellation` | HttpClient timeout sin token cancelado → `ErrorKind.Upstream` | ✅ |
| CT-PI-U06 | `HandleAsync_PropagatesCancellationToken_ToClient` | Token llega al cliente | ✅ |
| CT-PI-U07 | `HandleAsync_ReturnsFailure_WhenPollyThrowsTimeoutRejectedException` | Polly timeout → `ErrorKind.Upstream` (no escapa como 500) | ✅ |

### Integration (endpoint HTTP)

| ID | Test | Caso | Estado |
|----|------|------|--------|
| CT-PI-I01 | `GetPuntosInvitado_Returns200_WhenUpstreamSucceeds` | Mock cliente OK → 200 + envelope | ✅ |
| CT-PI-I02 | `GetPuntosInvitado_Returns502_WhenUpstreamThrowsHttpRequestException` | Error upstream → 502 | ✅ |
| CT-PI-I03 | `GetPuntosInvitado_Returns400_WhenIdIsNegative` | `id=-1` → 400 | ✅ |
| CT-PI-I04 | `GetPuntosInvitado_Returns404_WhenIdIsNotInt` | `id=abc` → 404 (route) | ✅ |
| ~~CT-PI-I05~~ | ~~`GetPuntosInvitado_Returns400_WhenStartDateMissing`~~ | ~~Sin `startDate` → 400~~ | ❌ eliminado — upstream sin params fecha |
| ~~CT-PI-I06~~ | ~~`GetPuntosInvitado_Returns400_WhenEndDateBeforeStartDate`~~ | ~~`endDate < startDate` → 400~~ | ❌ eliminado — upstream sin params fecha |
| CT-PI-I05 | `GetPuntosInvitado_ResponseEnvelopeHasExactlyThreeProperties` | Envelope = `{success, data, message}` | ✅ |
| CT-PI-I06 | `GetPuntosInvitado_Returns502_DoesNotLeakUpstreamUrlOrApiKey` | 502 body sin URL upstream ni `x-api-key` | ✅ |

### Contract (manual, fase 4)

| ID | Test | Caso | Estado |
|----|------|------|--------|
| CT-PI-C01 | curl staging con jugador con puntos | Shape confirmada: `{totalPoints, date}`. Staging con error interno (key/data issue) — shape validada vía Maycol | ✅ |

---

## Criterios aceptación

- [x] 13 tests automatizados verde (7 unit + 6 integration) — CT-PI-I05/I06 eliminados (fecha params removidos)
- [x] Build sin warnings
- [x] Spec actualizada con shape real `detailsPoints` confirmada Maycol 2026-05-04
- [x] `appsettings*.json` sin `ApiKey` real commiteada
- [ ] Cobertura módulo WebSol ≥ 80% post-feature (verificar post-commit)
- [ ] Postman v3 collection actualizada (paso 5)
