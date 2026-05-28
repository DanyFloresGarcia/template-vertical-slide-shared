# Test Spec: Sorteo Acumulación

> Metodología: [Harness Engineering](https://martinfowler.com/articles/harness-engineering.html) (Fowler 2026)
> Feature spec: [mc-sorteo-acumulacion.md](./mc-sorteo-acumulacion.md)

---

## Guide (Feedforward)

- Spec doc define contrato: input params, response DTO, params fijos
- SP: `sch_proyeccion.usp_reporte_torneo_ranking` en `bd_promocion_ejecucion`
- Params fijos: @IdPromocion=41, @IdSegmento=40
- idDetalle válidos: 1150-1173 (distintas fechas sorteo promo 41)
- SP tiene lógica condicional por `id_tipo_promocion` (1,2,3). TOP varía: 1000/150/sin límite

---

## Computational Sensors (Deterministas)

### CT-SA-01: Happy path — idDetalle válido retorna data
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150`
- **Assert:**
  - Status 200
  - Body matches `ApiResponse<List<SorteoAcumulacionItem>>`
  - `success == true`
  - `data` es array no vacío
  - Cada item tiene: Posicion(int), Tarjeta(string≠null), Documento(string≠null), Alias(string), Nombres(string), Puntos(int), FaltanPuntos(int), Premio(int), FechaInicio(datetime), IdJugadorOrigen(int), IdEjecutivo(int), NombreEjecutivo(string)
- **Tipo:** Integration (BD QA real)
- **Riesgo:** Medio

### CT-SA-02: Filtro por tarjeta
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150&tarjeta=80065346`
- **Assert:**
  - Status 200, success true
  - Todos los items tienen Tarjeta == "80065346" (o data vacía)
- **Tipo:** Integration

### CT-SA-03: Filtro por documento
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150&documento=12345678`
- **Assert:**
  - Status 200, success true
- **Tipo:** Integration

### CT-SA-04: Filtro por nombres (LIKE)
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150&nombres=MARIA`
- **Assert:**
  - Status 200, success true
  - Items contienen "MARIA" en Nombres
- **Tipo:** Integration

### CT-SA-05: Filtro tieneOpciones=1 (Todos)
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150&tieneOpciones=1`
- **Assert:**
  - Status 200, success true
  - Retorna más items que tieneOpciones=2 (default)
- **Tipo:** Integration

### CT-SA-06: Filtro tieneOpciones=3 (Sin opciones)
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150&tieneOpciones=3`
- **Assert:**
  - Status 200, success true
  - Items tienen Puntos == 0 (sin opciones canjeadas)
- **Tipo:** Integration

### CT-SA-07: Filtro por ejecutivo
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150&ejecutivo=0`
- **Assert:**
  - Status 200, IdEjecutivo == 0 en todos items
- **Tipo:** Integration

### CT-SA-08: idDetalle requerido — sin param retorna 400
- **Request:** `GET /api/reportes/sorteo/acumulacion`
- **Assert:**
  - Status 400
  - Error indica param requerido
- **Tipo:** Contract
- **Riesgo:** Alto

### CT-SA-09: idDetalle inválido retorna data vacía
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=999999`
- **Assert:**
  - Status 200, data == []
- **Tipo:** Integration

### CT-SA-10: Response envelope shape
- **Request:** Cualquier request válido
- **Assert:**
  - Body keys: `data`, `success`, `message`
- **Tipo:** Contract
- **Riesgo:** Alto

### CT-SA-11: Posicion ordenada ascendente
- **Request:** `GET /api/reportes/sorteo/acumulacion?idDetalle=1150`
- **Assert:**
  - data[i].Posicion <= data[i+1].Posicion
- **Tipo:** Contract (SP ordena por posición)

---

## Inferential Sensors (No-deterministas)

### IN-SA-01: Review manual en Scalar
- Verificar response visual, documentación matchea

### IN-SA-02: Comparar con PHP original
- Misma consulta en WebSol PHP → comparar rows

---

## Behaviour Harness

### BH-SA-01: Contrato spec ↔ implementación
- DTO `SorteoAcumulacionItem` matchea spec (12 campos)
- Params fijos matchean spec

### BH-SA-02: tieneOpciones default = 2
- Sin param tieneOpciones → SP recibe 2 (con opciones)
- Verificar que filtra jugadores sin opciones por defecto

---

## Deterministic Checkpoints

| # | Gate | Bloquea avance si falla |
|---|------|------------------------|
| 1 | CT-SA-08 (400 sin idDetalle) | Sí |
| 2 | CT-SA-01 (happy path) | Sí |
| 3 | CT-SA-10 (envelope shape) | Sí |

---

## Risk Tiering

| Riesgo | Tests |
|--------|-------|
| **Alto** | CT-SA-08, CT-SA-10 (validación, contrato) |
| **Medio** | CT-SA-01, CT-SA-05, CT-SA-06 (mapping, lógica tieneOpciones) |
| **Bajo** | CT-SA-02..04, CT-SA-07, CT-SA-09, CT-SA-11 (filtros, orden) |
