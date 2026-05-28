# Feature: Reporte Sorteos - Acumulación

## Qué
Endpoint que retorna ranking de acumulación MillonCity Sorteos ejecutando SP existente.

## Por qué
Migrar reporte desde WebSol PHP (`PromocionMillonCitySorteo.php`) a .NET 10. PHP usa `appqa_ejecucion` con SQL injection en GET params.

---

## Endpoint

GET /api/reportes/sorteo/acumulacion

---

## Input (query params)

| Param | Tipo | Requerido | SP Param | Nota |
|-------|------|-----------|----------|------|
| idDetalle | int | sí | @IdDetalle | Fecha/sorteo seleccionado |
| tarjeta | string | no | @Tarjeta | Default '' |
| documento | string | no | @Documento | Default '' |
| nombres | string | no | @Nombres | LIKE search |
| tieneOpciones | int | no | @TieneOpciones | 1=Todos, 2=Con opciones, 3=Sin opciones. Default 2 |
| ejecutivo | int | no | @Ejecutivo | -1=todos, 0=sin ejecutivo |

Params fijos (no expuestos):
- @IdPromocion = 41
- @IdSegmento = 40

---

## Response DTO: SorteoAcumulacionItem

| Campo | Tipo C# | SP Column |
|-------|---------|-----------|
| Posicion | int | Posicion |
| Tarjeta | string | Tarjeta |
| Documento | string | Documento |
| Alias | string | Alias |
| Nombres | string | Nombres |
| Puntos | int | Puntos (CAST) |
| FaltanPuntos | int | FaltanPuntos (CAST) |
| Premio | int | Premio (CAST) |
| FechaInicio | DateTime | FechaInicio |
| IdJugadorOrigen | int | IdJugadorOrigen |
| IdEjecutivo | int | IdEjecutivo |
| NombreEjecutivo | string | NombreEjecutivo |

Envelope: `ApiResponse<List<SorteoAcumulacionItem>>`

Nota: SP tiene lógica condicional por `id_tipo_promocion` (1, 2, 3, else). Las 4 ramas retornan las mismas 12 columnas. TOP varía: 1000 (tipo 1), 150 (tipo 2), sin límite (tipo 3).

---

## DB

- Servidor: TBD producción / 172.32.2.152\RESET,1482 (cloud QA AWS-RESET) / 10.99.202.4\DEMETER_QA,1482 (local dev)
- BD: bd_promocion_ejecucion
- SP: sch_proyeccion.usp_reporte_torneo_ranking
- Conexión PHP original: `appqa_ejecucion` (usr_test_deploy)

---

## Trazabilidad PHP

- Archivo: `PromocionMillonCitySorteo.php`
- Línea 4: `new MsSQL('appqa_ejecucion')`
- Línea 6-14: EXEC con params concatenados (SQL injection)
- Columnas HTML: Día del sorteo, Id Online, Alias, Nombres y Apellidos, Opciones Canjeadas, Opciones por canjear, Ejecutivo(a)
- JS: `ClienteMillonCitySorteo()` (jquery.js:1115)

---

## Fuera de scope

- Dropdowns (torneos, segmentos, fechas, ejecutivos) — endpoint separado futuro
- Cambios en SP
- Paginación custom
