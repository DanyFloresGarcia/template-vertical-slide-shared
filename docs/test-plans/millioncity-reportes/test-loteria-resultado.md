# Test Spec: Lotería Resultado

> Metodología: [Harness Engineering](https://martinfowler.com/articles/harness-engineering.html) (Fowler 2026)
> Feature spec: [mc-loteria-resultado.md](./mc-loteria-resultado.md)

---

## Guide (Feedforward)

- Spec doc define contrato: input params, response DTO, params fijos
- SP: `sch_ganadores.usp_reporte_promociones_mixtas_resultado` en `bd_promocion_resultado`
- Params fijos: @IdPromocion='42,43', @IdSegmento='41,42'
- Todos params opcionales. idDetalle default -1 (todas loterías)
- Mismo SP y DTO que Sorteo Resultado

---

## Computational Sensors (Deterministas)

### CT-LR-01: Happy path — sin params retorna todos ganadores
- **Request:** `GET /api/reportes/loteria/resultado`
- **Assert:**
  - Status 200
  - Body matches `ApiResponse<List<PromocionResultadoItem>>`
  - `success == true`
  - `data` es array no vacío
  - Cada item tiene: Posicion(long), Bloque(string), Puesto(string), Cuenta(string), IdJugadorOrigen(int), Alias(string), Nombres(string), Premio(decimal), MonedaPremio(string), FechaSorteo(string), NombreEjecutivo(string)
- **Tipo:** Integration (BD QA real)
- **Riesgo:** Medio

### CT-LR-02: Posicion es long (bigint)
- **Request:** `GET /api/reportes/loteria/resultado`
- **Assert:**
  - Posicion deserializa sin error
- **Tipo:** Contract
- **Riesgo:** Alto — mismo fix que sorteo resultado

### CT-LR-03: Filtro por idDetalle
- **Request:** `GET /api/reportes/loteria/resultado?idDetalle=1153`
- **Assert:**
  - Status 200, data filtrada
  - Menos items que sin filtro
- **Tipo:** Integration

### CT-LR-04: Filtro por tarjeta
- **Request:** `GET /api/reportes/loteria/resultado?tarjeta=80065346`
- **Assert:**
  - Status 200
  - Items con Cuenta == "80065346" (o vacío)
- **Tipo:** Integration

### CT-LR-05: Filtro por nombres (LIKE)
- **Request:** `GET /api/reportes/loteria/resultado?nombres=GARCIA`
- **Assert:**
  - Status 200
  - Items contienen "GARCIA" en Nombres
- **Tipo:** Integration

### CT-LR-06: Filtro por ejecutivo
- **Request:** `GET /api/reportes/loteria/resultado?ejecutivo=0`
- **Assert:**
  - Status 200, filtrado correcto
- **Tipo:** Integration

### CT-LR-07: Response envelope shape
- **Request:** Cualquier request
- **Assert:**
  - Body keys: `data`, `success`, `message`
- **Tipo:** Contract
- **Riesgo:** Alto

### CT-LR-08: Premio decimal y MonedaPremio válida
- **Request:** `GET /api/reportes/loteria/resultado`
- **Assert:**
  - Premio >= 0, MonedaPremio ∈ {"PEN", "USD"}
- **Tipo:** Contract

### CT-LR-09: FechaSorteo formato dd-MM-yyyy
- **Request:** `GET /api/reportes/loteria/resultado`
- **Assert:**
  - FechaSorteo matchea `\d{2}-\d{2}-\d{4}`
- **Tipo:** Contract

### CT-LR-10: Data diferente a Sorteo Resultado
- **Request:** `GET /api/reportes/loteria/resultado` vs `GET /api/reportes/sorteo/resultado`
- **Assert:**
  - Data sets son diferentes (distintos IdPromocion/IdSegmento)
  - Valida que params fijos distinguen correctamente
- **Tipo:** Integration
- **Riesgo:** Medio — valida que no retornan mismos datos

---

## Inferential Sensors (No-deterministas)

### IN-LR-01: Review manual en Scalar
- Verificar response visual, documentación matchea

### IN-LR-02: Comparar con PHP original
- `PromocionMillonCityLoteriaResultado.php` (nota: no deployado en QA)

---

## Behaviour Harness

### BH-LR-01: Contrato spec ↔ implementación
- DTO `PromocionResultadoItem` matchea spec (11 campos)
- Params fijos matchean spec: IdPromocion='42,43', IdSegmento='41,42'

### BH-LR-02: SP compartido con Sorteo Resultado
- Mismo SP, mismo DTO, diferentes params fijos
- Test CT-LR-10 valida diferenciación

### BH-LR-03: PHP nunca deployado en QA
- No hay baseline PHP para comparar en QA
- Comparar con producción si disponible

---

## Deterministic Checkpoints

| # | Gate | Bloquea avance si falla |
|---|------|------------------------|
| 1 | CT-LR-01 (happy path) | Sí |
| 2 | CT-LR-02 (Posicion long) | Sí — bug previo |
| 3 | CT-LR-07 (envelope shape) | Sí |
| 4 | CT-LR-10 (data ≠ sorteo) | Sí — valida params fijos |

---

## Risk Tiering

| Riesgo | Tests |
|--------|-------|
| **Alto** | CT-LR-02, CT-LR-07, CT-LR-10 (tipo, contrato, diferenciación) |
| **Medio** | CT-LR-01, CT-LR-08, CT-LR-09 (happy path, formato) |
| **Bajo** | CT-LR-03..06 (filtros opcionales) |
