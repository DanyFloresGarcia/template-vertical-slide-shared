# Feature: Reporte Lotería - Resultados

## Qué
Endpoint que retorna ganadores de lotería MillonCity ejecutando SP existente.

## Por qué
Migrar reporte desde WebSol PHP (`PromocionMillonCityLoteriaResultado.php`) a .NET 10. En QA el archivo PHP no existe (nunca deployado). En repo master fue corregido por Paul Farfán (commit a719a9f, 2026-02-06) de `appprod_resultado` a `appqa_resultado`.

---

## Endpoint

GET /api/reportes/loteria/resultado

---

## Input (query params)

| Param | Tipo | Requerido | SP Param | Nota |
|-------|------|-----------|----------|------|
| idDetalle | int | no | @IdDetalle | -1=todos. Default -1 |
| tarjeta | string | no | @Tarjeta | Default '' |
| nombres | string | no | @Nombres | LIKE search |
| ejecutivo | int | no | @Ejecutivo | -1=todos, 0=sin ejecutivo |

Params fijos (no expuestos):
- @IdPromocion = '42,43'
- @IdSegmento = '41,42'

---

## Response DTO

Mismo DTO que Reporte C (`SorteoResultadoItem`). Mismo SP, mismas columnas, solo params diferentes.

| Campo | Tipo C# | SP Column |
|-------|---------|-----------|
| Posicion | int | Posicion |
| Bloque | string | Bloque |
| Puesto | string | Puesto |
| Cuenta | string | Cuenta |
| IdJugadorOrigen | int | IdJugadorOrigen |
| Alias | string | Alias |
| Nombres | string | Nombres |
| Premio | decimal | Premio |
| MonedaPremio | string | MonedaPremio |
| FechaSorteo | string | FechaSorteo |
| NombreEjecutivo | string | NombreEjecutivo |

Envelope: `ApiResponse<List<SorteoResultadoItem>>`

---

## DB

- Servidor: TBD producción / 172.32.2.152\RESET,1482 (cloud QA AWS-RESET) / 10.99.202.4\DEMETER_QA,1482 (local dev)
- BD: bd_promocion_resultado
- SP: sch_ganadores.usp_reporte_promociones_mixtas_resultado (mismo que Reporte C)
- Conexión PHP original: `appqa_resultado` (usr_test_deploy)

---

## Trazabilidad PHP

- Archivo: `PromocionMillonCityLoteriaResultado.php`
- Línea 4: `new MsSQL('appqa_resultado')` (corregido en commit a719a9f, antes era `appprod_resultado`)
- Línea 6-12: EXEC con params concatenados (SQL injection)
- Columnas HTML: Día de la lotería, Id Online, Alias, Nombres y Apellidos, Premio S/, Ejecutivo(a)
- Dropdown fechas: `usp_reporte_listar_torneo_fecha_inicio 0,'41,42'` (appqa_config)
- JS: `ClienteMillonCityLoteriaResultado()` (jquery.js:1232)
- Estado QA: ❌ archivo no deployado en servidor

---

## Fuera de scope

- Dropdowns (fechas, ejecutivos) — endpoint separado futuro
- Cambios en SP
- Deploy del PHP en QA (irrelevante, se migra a .NET)
