# Feature: Reporte Lotería - Acumulación

## Qué
Endpoint que retorna reporte de acumulación MillonCity Lotería ejecutando SP existente.

## Por qué
Migrar reporte desde WebSol PHP (`PromocionMillonCityLoteria.php`) a .NET 10. PHP usa `appprod_ejecucion` que falla en QA (`$appProdEje_host` undeclared en versión deployada).

---

## Endpoint

GET /api/reportes/loteria/acumulacion

**Estado: ✅ Implementado**

---

## Input (query params)

| Param | Tipo | Requerido | SP Param | Nota |
|-------|------|-----------|----------|------|
| idDetalle | int | sí | @IdDetalle | Filtra segmento |
| tarjeta | string | no | @Tarjeta | Default '' |
| documento | string | no | @Documento | Default '' |
| nombres | string | no | @Nombres | LIKE search |
| ejecutivo | int | no | @Ejecutivo | -1=todos, 0=sin ejecutivo |

Params fijos (no expuestos):
- @IdPromocion = '42,43'
- @IdSegmento = '41,42'
- @TieneOpciones = -1 (SP lo recibe pero no lo usa en WHERE)

---

## Response DTO: LoteriaAcumulacionItem

| Campo | Tipo C# | SP Column |
|-------|---------|-----------|
| Posicion | int | Siempre 0 |
| Tarjeta | string | varchar(15) |
| Documento | string | varchar(20) |
| Alias | string | varchar(150) |
| Nombres | string | varchar(250) |
| Puntos | int | TicketsGanados |
| FaltanPuntos | int | TicketsNoLlenados |
| Premio | int | Siempre 0 |
| FechaInicio | DateTime | datetime |
| IdJugadorOrigen | int | id_jugador_online |
| IdEjecutivo | int | ISNULL → 0 |
| NombreEjecutivo | string | ISNULL → '' |

Envelope: `ApiResponse<List<LoteriaAcumulacionItem>>`
SP retorna max 1000 rows (TOP 1000), ordenado por FechaInicio ASC, FaltanPuntos DESC.

---

## DB

- Servidor: TBD producción / 10.99.202.4\DEMETER_QA,1482 (local dev) / 172.32.2.152\RESET,1482 (cloud QA AWS-RESET)
- BD: bd_promocion_ejecucion
- SP: sch_proyeccion.usp_reporte_loteria_acumulacion

---

## Trazabilidad PHP

- Archivo: `PromocionMillonCityLoteria.php`
- Línea 4: `new MsSQL('appprod_ejecucion')` (app_web_prom_r_websol)
- Línea 6-13: EXEC con params concatenados (SQL injection)
- @TieneOpciones comentado en PHP (línea 14)
- Columnas HTML: Día de la lotería, Id Online, Alias, Nombres y Apellidos, Cartillas ganadas, Cartillas por llenar, Ejecutivo(a)
- Dropdown fechas: `usp_reporte_listar_torneo_fecha_inicio 0,'41,42'` (appqa_config)
- JS: `ClienteMillonCityLoteria()` (jquery.js:1139)
- Estado QA: ❌ falla — `$appProdEje_host` undeclared en configuracion.php del servidor

---

## Fuera de scope

- Dropdowns (torneos, segmentos, fechas, ejecutivos) — endpoint separado futuro
- Cambios en SP
- Paginación custom (SP tiene TOP 1000)
