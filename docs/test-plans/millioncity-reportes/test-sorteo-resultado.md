# Test Spec: Sorteo Resultado

> Metodología: [Harness Engineering](https://martinfowler.com/articles/harness-engineering.html) (Fowler 2026)
> Feature spec: [mc-sorteo-resultado.md](./mc-sorteo-resultado.md)

---

## Guide (Feedforward)

- Spec doc define contrato: input params, response DTO, params fijos
- SP: `sch_ganadores.usp_reporte_promociones_mixtas_resultado` en `bd_promocion_resultado`
- Params fijos: @IdPromocion='41', @IdSegmento='40'
- Todos params opcionales. idDetalle default -1 (todos sorteos)
- SP compartido con Lotería Resultado (solo cambian params fijos)

---

## Computational Sensors (Deterministas)

### CT-SR-01: Happy path — sin params retorna todos ganadores
- **Request:** `GET /api/reportes/sorteo/resultado`
- **Assert:**
  - Status 200
  - Body matches `ApiResponse<List<PromocionResultadoItem>>`
  - `success == true`
  - `data` es array no vacío
  - Cada item tiene: Posicion(long), Bloque(string), Puesto(string), Cuenta(string), IdJugadorOrigen(int), Alias(string), Nombres(string), Premio(decimal), MonedaPremio(string), FechaSorteo(string), NombreEjecutivo(string)
- **Tipo:** Integration (BD QA real)
- **Riesgo:** Medio

### CT-SR-02: Posicion es long (bigint)
- **Request:** `GET /api/reportes/sorteo/resultado`
- **Assert:**
  - Posicion deserializa sin error (fix previo: int→long)
- **Tipo:** Contract
- **Riesgo:** Alto — bug anterior por tipo incorrecto

### CT-SR-03: Filtro por idDetalle
- **Request:** `GET /api/reportes/sorteo/resultado?idDetalle=1150`
- **Assert:**
  - Status 200, data filtrada por fecha sorteo
  - Menos items que sin filtro
- **Tipo:** Integration

### CT-SR-04: Filtro por tarjeta
- **Request:** `GET /api/reportes/sorteo/resultado?tarjeta=80065346`
- **Assert:**
  - Status 200
  - Items con Cuenta == "80065346" (o vacío)
- **Tipo:** Integration

### CT-SR-05: Filtro por nombres (LIKE)
- **Request:** `GET /api/reportes/sorteo/resultado?nombres=HAIDE`
- **Assert:**
  - Status 200
  - Items contienen "HAIDE" en Nombres
- **Tipo:** Integration

### CT-SR-06: Filtro por ejecutivo
- **Request:** `GET /api/reportes/sorteo/resultado?ejecutivo=1`
- **Assert:**
  - Status 200, filtrado correcto
- **Tipo:** Integration

### CT-SR-07: Response envelope shape
- **Request:** Cualquier request
- **Assert:**
  - Body keys: `data`, `success`, `message`
- **Tipo:** Contract
- **Riesgo:** Alto

### CT-SR-08: Premio es decimal (moneda)
- **Request:** `GET /api/reportes/sorteo/resultado`
- **Assert:**
  - Premio tiene valor decimal válido (≥0)
  - MonedaPremio es "PEN" o "USD"
- **Tipo:** Contract

### CT-SR-09: FechaSorteo formato dd-MM-yyyy
- **Request:** `GET /api/reportes/sorteo/resultado`
- **Assert:**
  - FechaSorteo matchea regex `\d{2}-\d{2}-\d{4}`
- **Tipo:** Contract

### CT-SR-10: Bloque contiene valores esperados
- **Request:** `GET /api/reportes/sorteo/resultado`
- **Assert:**
  - Bloque es "RANKING DIAMANTE" o nombre_sorteo del SP
- **Tipo:** Integration

---

## Inferential Sensors (No-deterministas)

### IN-SR-01: Review manual en Scalar
- Verificar response visual, documentación matchea

### IN-SR-02: Comparar con PHP original
- `PromocionMillonCitySorteoResultado.php` → misma consulta

---

## Behaviour Harness

### BH-SR-01: Contrato spec ↔ implementación
- DTO `PromocionResultadoItem` matchea spec (11 campos)
- Params fijos matchean spec

### BH-SR-02: SP compartido con Lotería Resultado
- Mismo SP, mismo DTO
- Solo @IdPromocion y @IdSegmento difieren

### BH-SR-03: Posicion usa ROW_NUMBER
- Valores secuenciales empezando desde 1

---

## Deterministic Checkpoints

| # | Gate | Bloquea avance si falla |
|---|------|------------------------|
| 1 | CT-SR-01 (happy path) | Sí |
| 2 | CT-SR-02 (Posicion long) | Sí — bug previo |
| 3 | CT-SR-07 (envelope shape) | Sí |

---

## Risk Tiering

| Riesgo | Tests |
|--------|-------|
| **Alto** | CT-SR-02, CT-SR-07 (tipo bigint, contrato) |
| **Medio** | CT-SR-01, CT-SR-08, CT-SR-09 (happy path, formato) |
| **Bajo** | CT-SR-03..06, CT-SR-10 (filtros, bloque) |
