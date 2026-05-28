# Spec: Feature Flags — PROD Reports Only (1.0.1)

**Estado:** ACTIVO  
**Feature:** `feature-flags-prod-reports-only`  
**Fecha:** 2026-05-07  
**Autor:** Jack Aguilar

---

## Contexto

La imagen `1.0.1` debe desplegarse en PROD con solo los 5 endpoints core. Los endpoints de `EtiquetasInvitado` y `PuntosInvitado` no están listos para PROD porque:
- URLs de upstream (BaseUrl) deben venir de Secrets Manager, no de appsettings
- ApiKey de PuntosInvitado no tiene secret PROD configurado
- La feature está pendiente de refactor de contrato upstream (ver memory: puntos_invitado_pendientes)

Se implementan feature flags de runtime para desactivarlos en PROD sin borrar código.

---

## Contrato

### Flags

| Flag | Sección config | Default appsettings.json | PROD override |
|------|---------------|--------------------------|---------------|
| `Features:EnableEtiquetasInvitado` | `Features` | `true` | `false` |
| `Features:EnablePuntosInvitado` | `Features` | `true` | `false` |

### Comportamiento por flag

| Flag | DI | Endpoint | Comportamiento |
|------|----|----------|----------------|
| `true` | Registra handler + HttpClient | Mapea ruta | Normal |
| `false` | Skip registro + fail-fast guard | No mapea ruta | GET → 404 |

### Endpoints afectados (gated)

- `GET /api/websol/invitados/{id:int}/etiquetas` — gated por `EnableEtiquetasInvitado`
- `GET /api/websol/invitados/{id:int}/puntos` — gated por `EnablePuntosInvitado`

### Endpoints NO afectados (siempre activos)

- `GET /api/websol/ejecutivos-cartera`
- `GET /api/reportes/loteria/acumulacion`
- `GET /api/reportes/sorteo/acumulacion`
- `GET /api/reportes/sorteo/resultado`
- `GET /api/reportes/loteria/resultado`

---

## Archivos modificados

| Archivo | Cambio |
|---------|--------|
| `src/Modules/WebSol/DependencyInjection.cs` | Wrap EtiquetasInvitado + PuntosInvitado en `if (flag)` |
| `src/Api/Endpoints/WebSolEndpoints.cs` | Wrap MapGet invitados en `if (flag)` vía `app.Configuration` |
| `src/Api/appsettings.json` | Agregar sección `Features` con ambos flags `true` |
| `src/Api/appsettings.Production.json` | Agregar `Features` ambos `false`; ELIMINAR bloques `EtiquetasPromociones` y `PuntosInvitado` |

---

## Restricciones

- `defaultValue: false` en `GetValue<bool>` — fail-safe, flag ausente = deshabilitado
- `appsettings.json` pone defaults `true` → dev y QA sin cambio de comportamiento
- NO usar IFeatureManager, Microsoft.FeatureManagement — overkill para 2 flags simples
- Las URLs y ApiKeys de upstream NO deben estar en appsettings (regla feedback_no_hardcode_upstream_urls)
- Cuando se activen en PROD: requiere spec separada para wiring Secrets Manager → IConfiguration

---

## Deuda técnica documentada

- `appsettings.json` aún tiene `EtiquetasPromociones.BaseUrl` y `PuntosInvitado.BaseUrl/ApiKey` hardcoded → siguiente sprint los mueve a Secrets Manager y elimina de appsettings
- `appsettings.Development.json` mantiene conexiones locales DemeterQA (correcto por ahora)
