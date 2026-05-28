# Handoff QA — GET /api/websol/invitados/{id}/etiquetas

**Fecha entrega:** 2026-04-30
**Branch:** `feature/report-millioncity` (commit `cd1f145`)
**Ambiente:** QA AWS Cloud
**Owner:** Jack Aguilar — jaaguilar@acity.com.pe

---

## 1. Acceso

### Base URL
```
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production
```

> **Custom Domain pendiente** Route53 (gestiona plataforma + seguridad). Por ahora usar URL execute-api.

### API Key (header obligatorio)
```
x-api-key: zE5bzul1Du70hty7ZlJVX15Sa3EJBBGh8YPco7Im
```

Sin API Key → `403 Forbidden`.

### Endpoint
```
GET /api/websol/invitados/{id}/etiquetas
```

### Postman
- Collection vigente: [`docs/specs/deploy/postman-col-satelites-qa-rest-api-v3.json`](../../specs/deploy/postman-col-satelites-qa-rest-api-v3.json)
- 9 items (8 endpoints + 1 negativo) con 17 response examples
- Variables ya pobladas: `BASE`, `API_KEY`, `ID_JUGADOR_TEST`

---

## 2. Casos QA

| ID QA | Caso | Input | Esperado HTTP | Esperado body |
|-------|------|-------|---------------|---------------|
| QA-EI-01 | Happy path | `id=0` | 200 | envelope con `etiquetasPromociones[]` no vacío |
| QA-EI-02 | id válido sin etiquetas | `id=99999999` | 200 | envelope con `etiquetasPromociones: []` |
| QA-EI-03 | id negativo | `id=-1` | 400 | `{ "error": "El parámetro 'id' debe ser mayor o igual a 0.", "detail": null }` |
| QA-EI-04 | id no entero | `id=abc` | 404 | body vacío (route constraint `{id:int}`) |
| QA-EI-05 | sin API Key | `id=0` (no header) | 403 | `{ "message": "Forbidden" }` |
| QA-EI-06 | health check liveness | GET `/health` | 200 | `{ "status": "Healthy", ... }` |
| QA-EI-07 | health check readiness | GET `/health/ready` | 200 | `{ "status": "Ready", "details": { "database": "Connected" } }` |

---

## 3. Schema response 200

```json
{
  "data": {
    "idJugadorUnificado": 0,
    "etiquetasPromociones": [
      {
        "idPromocion": 36,
        "idEjecucionSegmento": 1178,
        "idParticipante": 226013409,
        "tipoEtiqueta": "Último Final",
        "etiqueta": "VALE LA PENA JUGAR 14/02 (07/02 - 14/02)",
        "etiquetaHtml": "<div class=\"div_conteneador\">...</div>",
        "nombrePromocion": null
      }
    ]
  },
  "success": true,
  "message": null
}
```

### Validaciones contrato

- `idJugadorUnificado` **debe coincidir** con el `id` del path
- `etiquetasPromociones` siempre array (puede estar vacío)
- Field `etiquetaHtml` debe estar **camelCase** — si aparece `etiquetaHTML` (mayúscula) → bug parsing, reportar
- `nombrePromocion` es nullable
- HTTP headers: `Content-Type: application/json`, `X-Correlation-Id: <guid>`

---

## 4. Criterio aceptación

- [ ] Todos casos QA-EI-01..07 PASS
- [ ] Body responses NO contienen URL upstream interna (`ext-api.acity.com.pe`)
- [ ] Body responses NO contienen stack traces ni excepciones internas
- [ ] Tiempos respuesta < 5s (timeout upstream)
- [ ] X-Correlation-Id presente en todos responses
- [ ] Mensajes de error en español, claros para usuario final

---

## 5. Probar con múltiples IDs (Postman Runner)

**Tests automáticos** ya embebidos en request `08 Etiquetas Invitado` (Tab **Tests**) — validan:
- Status correcto según rango ID (200 / 400 / 404)
- Shape envelope `{ success, data: { idJugadorUnificado, etiquetasPromociones[] } }`
- `idJugadorUnificado` coincide con input
- Field `etiquetaHtml` camelCase (no `etiquetaHTML`)
- No leak URL upstream / stack traces
- Tiempo respuesta < 5s
- Header `X-Correlation-Id` presente

### Opción A — 1 ID rápido
Postman → Collection → Variables → editar `ID_JUGADOR_TEST` → Save → Send request `08`.

### Opción B — Batch IDs vía Runner (recomendado QA)

1. Usar archivo plantilla: [`ids-qa.csv`](ids-qa.csv) (editable, agregar IDs reales QA)
2. Postman → Collection `Col Satelites QA — REST API v3` → click **Run** (top-right)
3. Drag solo request `08 Etiquetas Invitado` al área Run
4. **Data file** → seleccionar `ids-qa.csv`
5. Iterations auto-detecta filas
6. Click **Run** → ejecuta 1 request por fila, sustituye `{{ID_JUGADOR_TEST}}`
7. Ver tab **Test Results** por iteración (verde/rojo)

### Opción C — Path inline (1-shot, sin guardar)
Editar URL request `08`:
```
{{BASE}}/api/websol/invitados/12345/etiquetas
```
Send → revertir a `{{ID_JUGADOR_TEST}}` después.

---

## 6. Reportar bugs

Incluir en cada bug:
1. **Caso QA** (ej. QA-EI-03)
2. **HTTP status real** vs esperado
3. **Body completo** del response
4. **`X-Correlation-Id`** del header
5. **Timestamp** UTC del request
6. **Curl exacto** ejecutado

Canal: Azure DevOps work item col-satelites-integracion

---

## 7. Endpoints adicionales en mismo deploy (regresión)

Smoke 2026-04-30 confirma 7 endpoints previos siguen OK post-deploy nueva imagen:

| Endpoint | HTTP | Tiempo |
|----------|------|--------|
| `/health` | 200 | <1s |
| `/health/ready` | 200 | <1s |
| `/api/websol/ejecutivos-cartera` | 200 | ~0.6s |
| `/api/reportes/loteria/acumulacion?idDetalle=1153` | 200 | ~0.9s |
| `/api/reportes/sorteo/acumulacion?idDetalle=1` | 200 | ~0.7s |
| `/api/reportes/sorteo/resultado` | 200 | ~1.1s |
| `/api/reportes/loteria/resultado` | 200 | ~1.2s |

> Si primer request da 500 → cold start SQL pool. Reintentar; <2s warmed.

---

## 8. Documentación referencia

| Doc | Propósito |
|-----|-----------|
| [`spec-etiquetas-invitado.md`](../../specs/etiquetas-invitado/spec-etiquetas-invitado.md) | Contrato técnico, modelo, edge cases |
| [`test-plan.md`](test-plan.md) | Plan tests completo (unit + integration + contract) |
| [`plan-entrega-qa.md`](../../specs/etiquetas-invitado/plan-entrega-qa.md) | Plan entrega 9 fases (estado actual) |
| [`postman-...-v3.json`](../../specs/deploy/postman-col-satelites-qa-rest-api-v3.json) | Collection Postman LLM-ready (con tests automáticos embebidos en `08 Etiquetas Invitado`) |
| [`ids-qa.csv`](ids-qa.csv) | Plantilla data file Postman Runner para batch testing |
| [`estado-deploy-aws.md`](../../specs/deploy/estado-deploy-aws.md) | Snapshot infra AWS QA |

---

## 9. Soporte

| Rol | Persona | Cuando contactar |
|-----|---------|------------------|
| Owner código | Jack Aguilar (jaaguilar@acity.com.pe) | Bugs funcionales, contrato, performance |
| DBA | Cafu | 500 errors con SQL exception (permisos, timeout DB) |
| DevOps / LT | Dany Flores García | Infra AWS, ECS, API Gateway, deploy |
| Upstream API | Maycol | 502 sostenido, cambios en `api-promociones-web` |
