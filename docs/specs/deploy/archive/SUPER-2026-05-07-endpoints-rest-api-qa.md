# Endpoints REST API — QA AWS Cloud

**Fecha:** 2026-04-30
**Ambiente:** QA AWS Cloud (servidor `172.32.2.152\RESET,1482`)
**Base URL:** `https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production`
**Custom Domain (alt):** `https://api-qa-col-satelite.acity.com.pe`
**Postman Collection:** [`postman-col-satelites-qa-rest-api-v3.json`](./postman-col-satelites-qa-rest-api-v3.json)

---

## Autenticación

Todos los endpoints requieren API Key:

| Header | Valor |
|--------|-------|
| `x-api-key` | `zE5bzul1Du70hty7ZlJVX15Sa3EJBBGh8YPco7Im` |

Sin API Key → `403 Forbidden`.

---

## Resumen 8 endpoints + 1 negativo

| # | Método | Path | Descripción |
|---|--------|------|-------------|
| 1 | GET | `/health` | Liveness check |
| 2 | GET | `/health/ready` | Readiness + DB connectivity |
| 3 | GET | `/api/websol/ejecutivos-cartera` | Lista ejecutivos de cartera |
| 4 | GET | `/api/reportes/loteria/acumulacion` | Acumulación lotería MillonCity |
| 5 | GET | `/api/reportes/sorteo/acumulacion` | Acumulación sorteo MillonCity |
| 6 | GET | `/api/reportes/sorteo/resultado` | Ganadores sorteo MillonCity |
| 7 | GET | `/api/reportes/loteria/resultado` | Ganadores lotería MillonCity |
| 8 | GET | `/api/websol/invitados/{id}/etiquetas` | Etiquetas de invitado (proxy upstream) |
| 0 | GET | `/health` (sin x-api-key) | Negativo — 403 esperado |

---

## 1. Health Check

```
GET /health
```

Liveness check. No accede DB. Usado por ALB target group.

**Response 200**
```json
{
  "status": "Healthy",
  "timestamp": "2026-04-29T14:32:59.1312801Z",
  "version": "1.0.0",
  "service": "Col.Satelites.Integration",
  "details": null
}
```

---

## 2. Health Ready

```
GET /health/ready
```

Readiness check. Confirma DB y providers cargados.

**Response 200**
```json
{
  "status": "Ready",
  "timestamp": "2026-04-29T14:28:30.1096138Z",
  "version": "1.0.0",
  "service": "Col.Satelites.Integration",
  "details": {
    "database": "Connected",
    "providers": "Loaded"
  }
}
```

> En QA AWS cloud, `database` debe decir `Connected`. Si dice `Disconnected` → revisar secret y conectividad SG.

---

## 3. Listar Ejecutivos Cartera

```
GET /api/websol/ejecutivos-cartera
```

Lista ejecutivos activos con `codigo_ejecutivo IS NOT NULL`, ordenados por nombre ASC.

**Origen**
- BD: `bd_promocion_ejecucion`
- SP: `sch_colsat.usp_listar_ejecutivos_cartera`
- Tabla: `sch_colsat.tt_invt_invitado_cartera` (filtro `flg_persistente = 1`)

**Parámetros:** ninguno.

**Response 200**
```json
{
  "data": [
    {
      "codigoEjecutivo": 24,
      "nombreEjecutivo": "JUAN MANUEL CONDORI HERBERT"
    }
  ],
  "success": true,
  "message": null
}
```

**Estado QA cloud:** ✓ PASS (post-GRANT EXECUTE, 2026-04-29).

---

## 4. Lotería Acumulación

```
GET /api/reportes/loteria/acumulacion?idDetalle={int}
```

Ranking de acumulación de tickets/cartillas para lotería MillonCity. **TOP 1000** ordenado por `FechaInicio ASC, FaltanPuntos DESC`.

**Origen**
- BD: `bd_promocion_ejecucion`
- SP: `sch_proyeccion.usp_reporte_loteria_acumulacion`
- Params fijos (no expuestos): `@IdPromocion='42,43'`, `@IdSegmento='41,42'`, `@TieneOpciones=-1`

**Parámetros**

| Param | Tipo | Req | Default | Descripción |
|-------|------|:---:|---------|-------------|
| `idDetalle` | int | ✓ | — | ID `id_segmento_promocion_detalle`. Ej: 1153 (Ene 2026), 1158 (Feb), 1163 (Mar), 1169 (Abr), 1174 (May) |
| `tarjeta` | string | | — | Tarjeta exacta (ej: 80065346) |
| `documento` | string | | — | Documento exacto |
| `nombres` | string | | — | LIKE `'%valor%'` |
| `ejecutivo` | int | | -1 | -1=todos, 0=sin ejecutivo, otro=filtrar |

**Response 200**
```json
{
  "data": [
    {
      "posicion": 0,
      "tarjeta": "70000999",
      "documento": "43309842",
      "alias": "Rasivoj",
      "nombres": "JORGE LUIS HUAMAN",
      "puntos": 1,
      "faltanPuntos": 0,
      "premio": 0,
      "fechaInicio": "2026-01-02T23:00:00",
      "idJugadorOrigen": 1567,
      "idEjecutivo": 24,
      "nombreEjecutivo": "JUAN MANUEL CONDORI HERBERT"
    }
  ],
  "success": true,
  "message": null
}
```

**Response 400** — falta `idDetalle`:
```json
{ "error": "El parámetro 'idDetalle' es requerido." }
```

**Estado QA cloud:** ✓ Funciona con `idDetalle=1153`.

---

## 5. Sorteo Acumulación

```
GET /api/reportes/sorteo/acumulacion?idDetalle={int}
```

Ranking de acumulación de opciones/puntos para sorteo MillonCity. TOP varía: 1000 (tipo 1), 150 (tipo 2), sin límite (tipo 3).

**Origen**
- BD: `bd_promocion_ejecucion`
- SP: `sch_proyeccion.usp_reporte_torneo_ranking`
- Params fijos: `@IdPromocion=41`, `@IdSegmento=40`

**Parámetros**

| Param | Tipo | Req | Default | Descripción |
|-------|------|:---:|---------|-------------|
| `idDetalle` | int | ✓ | — | ID `id_segmento_promocion_detalle`. Ej: 1150-1173 |
| `tarjeta` | string | | — | Tarjeta exacta |
| `documento` | string | | — | Documento exacto |
| `nombres` | string | | — | LIKE `'%valor%'` |
| `tieneOpciones` | int | | 2 | 1=Todos, 2=Con opciones, 3=Sin opciones |
| `ejecutivo` | int | | -1 | -1=todos, 0=sin ejecutivo, otro=filtrar |

**Response 200** — mismo shape que endpoint 4 (campos: posicion, tarjeta, documento, alias, nombres, puntos, faltanPuntos, premio, fechaInicio, idJugadorOrigen, idEjecutivo, nombreEjecutivo).

**Response 400** — falta `idDetalle`.

**Estado QA cloud:** ✓ Funciona con `idDetalle=1150` (con datos). `idDetalle=1` retorna `data: []`.

---

## 6. Sorteo Resultado

```
GET /api/reportes/sorteo/resultado
```

Ganadores del sorteo MillonCity con premios asignados.

**Origen**
- BD: `bd_promocion_resultado`
- SP: `sch_colsat.usp_reporte_promociones_mixtas_resultado`
- Params fijos: `@IdPromocion='41'`, `@IdSegmento='40'`
- SP compartido con endpoint 7 (cambian solo `IdPromocion`/`IdSegmento`)

**Parámetros (todos opcionales)**

| Param | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `idDetalle` | int | -1 | -1=todos los sorteos |
| `tarjeta` | string | — | Tarjeta exacta |
| `nombres` | string | — | LIKE `'%valor%'` |
| `ejecutivo` | int | -1 | -1=todos, 0=sin ejecutivo |

**Response 200**
```json
{
  "data": [
    {
      "posicion": 1,
      "bloque": "RANKING DIAMANTE",
      "puesto": "1",
      "cuenta": "80065346",
      "idJugadorOrigen": 12345,
      "alias": "Player1",
      "nombres": "JOSE PEREZ",
      "premio": 5000.00,
      "monedaPremio": "PEN",
      "fechaSorteo": "15-04-2026",
      "nombreEjecutivo": "JUAN CONDORI"
    }
  ],
  "success": true,
  "message": null
}
```

**Estado QA cloud:** ✓ PASS (post-GRANT SELECT cascada, 2026-04-29).

---

## 7. Lotería Resultado

```
GET /api/reportes/loteria/resultado
```

Ganadores de lotería MillonCity con premios asignados.

**Origen**
- BD: `bd_promocion_resultado`
- SP: `sch_colsat.usp_reporte_promociones_mixtas_resultado`
- Params fijos: `@IdPromocion='42,43'`, `@IdSegmento='41,42'`

**Parámetros:** mismos que endpoint 6.

**Response 200:** mismo shape que endpoint 6.

**Estado QA cloud:** ✓ PASS (post-GRANT SELECT cascada, 2026-04-29. Mismo GRANT que endpoint 6).

---

## 8. Etiquetas Invitado

```
GET /api/websol/invitados/{id}/etiquetas
```

Proxy HTTP hacia `api-promociones-web` (upstream interno). Retorna etiquetas asignadas al invitado.

**Origen**
- Upstream: `IEtiquetasPromocionesClient` → `api-promociones-web` (HTTP)
- Handler: `GetEtiquetasInvitadoHandler`
- No accede DB directamente.

**Parámetros de ruta**

| Param | Tipo | Req | Descripción |
|-------|------|:---:|-------------|
| `id` | int | ✓ | ID del invitado (jugador) |

**Response 200**
```json
{
  "data": [
    {
      "idEtiqueta": 5,
      "nombreEtiqueta": "VIP",
      "color": "#FFD700"
    }
  ],
  "success": true,
  "message": null
}
```

**Response 404** — invitado no encontrado:
```json
{ "error": "Invitado no encontrado." }
```

**Estado QA cloud:** ✓ PASS (2026-04-29). Upstream disponible en QA.

---

## 0. Negativo — Sin API Key

```
GET /health
(sin header x-api-key)
```

**Response 403**
```json
{ "message": "Forbidden" }
```

Validación que API Gateway exige API Key.

---

## Errores comunes

| HTTP | Causa típica |
|------|-------------|
| 200 | OK |
| 400 | Falta param requerido (`idDetalle` en endpoints 4/5) |
| 403 | API Key faltante o inválida |
| 500 | Error DB (permisos faltantes, conexión perdida) |

---

## Estado smoke test 2026-04-29 (post-GRANTs DBA)

| # | Endpoint | Status | Notas |
|---|----------|:------:|-------|
| 1 | `/health` | ✓ 200 | Healthy |
| 2 | `/health/ready` | ✓ 200 | DB Connected |
| 3 | `/api/websol/ejecutivos-cartera` | ✓ 200 | Post-GRANT EXECUTE |
| 4 | `/api/reportes/loteria/acumulacion?idDetalle=1153` | ✓ 200 | Datos OK |
| 5 | `/api/reportes/sorteo/acumulacion?idDetalle=1150` | ✓ 200 | Datos OK |
| 6 | `/api/reportes/sorteo/resultado` | ✓ 200 | Post-GRANT SELECT cascada |
| 7 | `/api/reportes/loteria/resultado` | ✓ 200 | Post-GRANT SELECT cascada |
| 8 | `/api/websol/invitados/1/etiquetas` | ✓ 200 | Proxy upstream OK |
| 0 | `/health` sin API Key | ✓ 403 | Forbidden esperado |

**Total: 9/9 PASS** (8/8 endpoints + 1 negativo). Fase 5 cerrada.

---

## Referencias

- Postman Collection: [`postman-col-satelites-qa-rest-api-v3.json`](./postman-col-satelites-qa-rest-api-v3.json)
- Plan deploy Fase 5: [`archive/EXEC-2026-04-29-fase5-secret-cloud-qa.md`](./archive/EXEC-2026-04-29-fase5-secret-cloud-qa.md)
- Estado infra AWS: [`estado-deploy-aws.md`](./estado-deploy-aws.md)
- Permisos DBA pendientes: [`../../requests/cartera/solicitud-permisos-dba-fase5.md`](../../requests/cartera/solicitud-permisos-dba-fase5.md)
- Custom Domain: [`archive/EXEC-2026-04-28-fase4-custom-domain-qa.md`](./archive/EXEC-2026-04-28-fase4-custom-domain-qa.md)
