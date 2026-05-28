# Test Spec: Lotería Acumulación

> Metodología: [Harness Engineering](https://martinfowler.com/articles/harness-engineering.html) (Fowler 2026)
> Feature spec: [mc-loteria-acumulacion.md](./mc-loteria-acumulacion.md)

---

## Guide (Feedforward)

- Spec doc define contrato: input params, response DTO, params fijos
- SP: `sch_proyeccion.usp_reporte_loteria_acumulacion` en `bd_promocion_ejecucion`
- Params fijos: @IdPromocion='42,43', @IdSegmento='41,42', @TieneOpciones=-1
- idDetalle válidos: 1153 (Ene 2026), 1158 (Feb), 1163 (Mar), 1169 (Abr), 1174 (May)

---

## Computational Sensors (Deterministas)

### CT-LA-01: Happy path — idDetalle válido retorna data
- **Request:** `GET /api/reportes/loteria/acumulacion?idDetalle=1153`
- **Assert:**
  - Status 200
  - Body matches `ApiResponse<List<LoteriaAcumulacionItem>>`
  - `success == true`
  - `data` es array no vacío
  - Cada item tiene: Posicion(int), Tarjeta(string≠null), Documento(string≠null), Alias(string), Nombres(string), Puntos(int), FaltanPuntos(int), Premio(int), FechaInicio(datetime), IdJugadorOrigen(int), IdEjecutivo(int), NombreEjecutivo(string)
- **Tipo:** Integration (BD QA real)
- **Riesgo:** Medio — valida mapping Dapper completo

### CT-LA-02: Filtro por tarjeta
- **Request:** `GET /api/reportes/loteria/acumulacion?idDetalle=1153&tarjeta=80065346`
- **Assert:**
  - Status 200, success true
  - Todos los items tienen Tarjeta == "80065346" (o data vacía si no existe)
- **Tipo:** Integration

### CT-LA-03: Filtro por documento
- **Request:** `GET /api/reportes/loteria/acumulacion?idDetalle=1153&documento=12345678`
- **Assert:**
  - Status 200, success true
  - Filtrado correcto o array vacío
- **Tipo:** Integration

### CT-LA-04: Filtro por nombres (LIKE)
- **Request:** `GET /api/reportes/loteria/acumulacion?idDetalle=1153&nombres=JUAN`
- **Assert:**
  - Status 200, success true
  - Todos los items contienen "JUAN" en Nombres (case-insensitive)
- **Tipo:** Integration

### CT-LA-05: Filtro por ejecutivo
- **Request:** `GET /api/reportes/loteria/acumulacion?idDetalle=1153&ejecutivo=0`
- **Assert:**
  - Status 200, success true
  - Todos los items tienen IdEjecutivo == 0
- **Tipo:** Integration

### CT-LA-06: idDetalle requerido — sin param retorna 400
- **Request:** `GET /api/reportes/loteria/acumulacion`
- **Assert:**
  - Status 400
  - Error indica param requerido
- **Tipo:** Contract
- **Riesgo:** Alto — valida validación de input

### CT-LA-07: idDetalle inválido retorna data vacía
- **Request:** `GET /api/reportes/loteria/acumulacion?idDetalle=999999`
- **Assert:**
  - Status 200
  - `data` es array vacío `[]`
  - `success == true`
- **Tipo:** Integration

### CT-LA-08: Response envelope shape
- **Request:** Cualquier request válido
- **Assert:**
  - Body tiene exactamente keys: `data`, `success`, `message`
  - No hay keys extra
- **Tipo:** Contract
- **Riesgo:** Alto — contrato público

### CT-LA-09: Max rows ≤ 1000
- **Request:** `GET /api/reportes/loteria/acumulacion?idDetalle=1153`
- **Assert:**
  - `data.length <= 1000`
- **Tipo:** Contract (SP tiene TOP 1000)

---

## Inferential Sensors (No-deterministas)

### IN-LA-01: Review manual en Scalar
- Abrir Scalar UI → ejecutar request → verificar response visualmente
- Validar que documentación OpenAPI matchea response real

### IN-LA-02: Comparar con PHP original
- Ejecutar misma consulta en WebSol PHP (si disponible)
- Comparar cantidad de rows y valores de campos clave

---

## Behaviour Harness

### BH-LA-01: Contrato spec ↔ implementación
- Verificar que DTO `LoteriaAcumulacionItem` tiene mismos campos que spec
- Verificar que params fijos (@IdPromocion, @IdSegmento) matchean spec

### BH-LA-02: Posicion siempre 0
- SP retorna Posicion=0 para lotería (no hay ranking)
- Verificar en response real

### BH-LA-03: Premio siempre 0
- SP retorna Premio=0 para lotería acumulación
- Verificar en response real

---

## Deterministic Checkpoints

| # | Gate | Bloquea avance si falla |
|---|------|------------------------|
| 1 | CT-LA-06 (400 sin idDetalle) | Sí — validación input |
| 2 | CT-LA-01 (happy path) | Sí — funcionalidad core |
| 3 | CT-LA-08 (envelope shape) | Sí — contrato público |

---

## Risk Tiering

| Riesgo | Tests |
|--------|-------|
| **Alto** | CT-LA-06, CT-LA-08 (validación, contrato) |
| **Medio** | CT-LA-01 (mapping Dapper), CT-LA-09 (límite rows) |
| **Bajo** | CT-LA-02..05 (filtros opcionales), BH-LA-02..03 (valores fijos) |
