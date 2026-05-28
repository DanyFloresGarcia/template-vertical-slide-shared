# Feature: Reporte Sorteos - Resultados

## Qué
Endpoint que retorna ganadores de sorteos MillonCity ejecutando SP existente.

## Por qué
Migrar reporte desde WebSol PHP (`PromocionMillonCitySorteoResultado.php`) a .NET 10.

---

## Endpoint

GET /api/reportes/sorteo/resultado

---

## Input (query params)

| Param | Tipo | Requerido | SP Param | Nota |
|-------|------|-----------|----------|------|
| idDetalle | int | no | @IdDetalle | -1=todos. Default -1 |
| tarjeta | string | no | @Tarjeta | Default '' |
| nombres | string | no | @Nombres | LIKE search |
| ejecutivo | int | no | @Ejecutivo | -1=todos, 0=sin ejecutivo |

Params fijos (no expuestos):
- @IdPromocion = '41'
- @IdSegmento = '40'

Nota: Sin @Documento ni @TieneOpciones (a diferencia de acumulación).

---

## Response DTO: SorteoResultadoItem

| Campo | Tipo C# | SP Column |
|-------|---------|-----------|
| Posicion | int | Posicion (ROW_NUMBER) |
| Bloque | string | Bloque ('RANKING DIAMANTE' o nombre_sorteo) |
| Puesto | string | Puesto (varchar, puede ser '') |
| Cuenta | string | Cuenta (tarjeta) |
| IdJugadorOrigen | int | IdJugadorOrigen |
| Alias | string | Alias |
| Nombres | string | Nombres (nombre + apellido) |
| Premio | decimal | Premio (monto_premio) |
| MonedaPremio | string | MonedaPremio (moneda_promocion) |
| FechaSorteo | string | FechaSorteo (FORMAT dd-MM-yyyy) |
| NombreEjecutivo | string | NombreEjecutivo |

Envelope: `ApiResponse<List<SorteoResultadoItem>>`

---

## DB

- Servidor: TBD producción / 172.32.2.152\RESET,1482 (cloud QA AWS-RESET) / 10.99.202.4\DEMETER_QA,1482 (local dev)
- BD: bd_promocion_resultado
- SP: sch_ganadores.usp_reporte_promociones_mixtas_resultado
- Conexión PHP original: `appqa_resultado` (usr_test_deploy)

SP compartido con Reporte D (Lotería Resultado), solo cambian IdPromocion e IdSegmento.

---

## Trazabilidad PHP

- Archivo: `PromocionMillonCitySorteoResultado.php`
- Línea 4: `new MsSQL('appqa_resultado')`
- Línea 6-12: EXEC con params concatenados (SQL injection)
- Columnas HTML: Día del sorteo, Id Online, Alias, Nombres y Apellidos, Premio S/, Ejecutivo(a)
- Premio renderizado: `"S/ " . round($p["Premio"], 0)`
- JS: `ClienteMillonCitySorteoResultado()` (jquery.js:1188)

---

## Fuera de scope

- Dropdowns (fechas, ejecutivos) — endpoint separado futuro
- Cambios en SP
- Filtro especial de FortunePlay (@IdPromocion=36, monto_premio > 1)
