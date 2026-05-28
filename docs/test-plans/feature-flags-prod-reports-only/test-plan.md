# Test Plan: Feature Flags — PROD Reports Only

**Feature:** `feature-flags-prod-reports-only`  
**Fecha:** 2026-05-07

---

## Fases

### Fase 1 — Unit / DI (no aplica — comportamiento es config-driven, no lógica)

Sin tests unitarios. La lógica es `if (bool)` sobre config — trivial, cubierto por integración.

### Fase 2 — Integration (WebApplicationFactory)

Archivo: `tests/WebSol.IntegrationTests/FeatureFlagsTests.cs`

| ID | Descripción | Flags | Método | Path | Expected |
|----|-------------|-------|--------|------|----------|
| CT-FF-01 | Puntos endpoint 404 cuando flag false | EnablePuntos=false | GET | `/api/websol/invitados/1/puntos` | 404 |
| CT-FF-02 | Etiquetas endpoint 404 cuando flag false | EnableEtiquetas=false | GET | `/api/websol/invitados/1/etiquetas` | 404 |
| CT-FF-03 | Core endpoint cartera sigue activo cuando ambos flags false | ambos false | GET | `/api/websol/ejecutivos-cartera` | ≠ 404 |
| CT-FF-04 | Ambos flags false → startup no lanza excepción | ambos false | App start | — | No throw |
| CT-FF-05 | Flags true → tests existentes CT-PI-* y CT-EI-* siguen pasando | ambos true (default) | (regression) | — | Sin cambio |

### Fase 3 — Build

| Check | Comando | Expected |
|-------|---------|----------|
| Compilación | `dotnet build` | 0 errors, 0 warnings nuevos |
| Tests completos | `dotnet test` | All green |
| Docker build | `docker build -t col-satelites-integration:1.0.1 .` | Build OK |

---

## Estados

| ID | Estado |
|----|--------|
| CT-FF-01 | PENDING |
| CT-FF-02 | PENDING |
| CT-FF-03 | PENDING |
| CT-FF-04 | PENDING |
| CT-FF-05 | PENDING (regression) |
