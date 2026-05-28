# Metodología API-First + SDD para Trabajo en Equipo

**Owner:** Jack Aguilar
**Audiencia:** Equipo dev/QA/integradores que consumen APIs Col.Satelites
**Última actualización:** 2026-04-29

---

## Principio core

> **El contrato de API es la fuente de verdad. Todo lo demás (código, tests, docs, integraciones) deriva del contrato.**

Lo que entregamos a un consumidor (equipo interno, partner, agente LLM) es **una colección Postman auto-suficiente**. No un README aparte. No un Word con capturas. Una colección que el receptor importa y ya tiene:
- URLs
- Auth
- Params (con descripciones, defaults, requeridos)
- Response shapes con ejemplos reales
- Códigos de error y causas
- Links a docs profundas si necesita más

---

## Por qué este approach

| Problema clásico | Cómo lo resuelve API-first/SDD |
|------------------|-------------------------------|
| Doc desactualizada vs código | Spec es código generador (test → impl → doc) |
| Onboarding lento | Importas collection → consumes en 5 min |
| LLMs no entienden APIs internas | JSON enriquecido = LLM lee y genera código integrador solo |
| "¿Cómo se llama el campo X?" en Slack | Está en `description` del request |
| Errores 500 misteriosos | Cada response example incluye el error real |

---

## Flujo de trabajo (orden estricto)

### Fase 1: SDD — Spec antes de código

Antes de escribir CUALQUIER línea de producción:

1. **`docs/specs/<feature>/spec-*.md`** — contrato API + modelo + edge cases
2. **`docs/test-plans/<feature>/test-plan.md`** — fases, tabla tests, estados
3. Define endpoint, params, response shape **en spec primero**
4. Aprobación humana del contrato → recién pasamos a Fase 2

**Sin spec aprobado → STOP. No hay código.**

### Fase 2: TDD — Tests antes de implementación

1. **RED** — test falla (no hay impl)
2. **GREEN** — impl mínima pasa test
3. **REFACTOR** — limpiar manteniendo verde
4. Cobertura mínima 80%

### Fase 3: Endpoint con metadata embedded

En el código del endpoint (Minimal API), embebes la doc:

```csharp
.WithName("GetLoteriaAcumulacion")
.WithSummary("Reporte de acumulación de lotería MillonCity")
.WithDescription("""
    ## Origen
    - BD: bd_promocion_ejecucion
    - SP: sch_proyeccion.usp_reporte_loteria_acumulacion

    ## Parámetros
    - idDetalle (req): ID segmento

    ## Response
    Envelope ApiResponse<List<LoteriaAcumulacionItem>>
    """)
.Produces<ApiResponse<List<LoteriaAcumulacionItem>>>(200)
.Produces<ErrorResponse>(400);
```

Esta metadata feeds:
- Scalar / OpenAPI auto-generado en `/scalar/v1`
- Postman collection (manual o vía export)
- Doc consumible por agentes LLM

### Fase 4: Postman collection enriquecida

Estándar mínimo de cada request en la collection:

| Campo | Requerido | Contenido |
|-------|:---------:|-----------|
| `name` | ✓ | `## Numero Nombre` |
| `request.method` | ✓ | GET/POST/etc |
| `request.header` | ✓ | API Key + Content-Type |
| `request.url` | ✓ | Con `{{BASE}}` y query params documentados |
| `request.url.query[].description` | ✓ | Cada param con descripción + default + req/opt |
| `request.description` | ✓ | Markdown con: origen DB/SP, params tabla, response shape, ejemplos, estado |
| `response[]` | ✓ | Mínimo 1 happy path + 1 error path con body real |

**Anti-pattern:** collection con solo URL y método. Eso obliga al consumidor a ir a Slack o leer código.

### Fase 5: Compartir = exportar collection

```
1. Postman → Workspace → Export → Collection v2.1
2. Subir JSON al repo: docs/specs/deploy/postman-*.json
3. Compartir link al JSON o importar directo a Postman cloud workspace
4. Consumidor importa → tiene todo
```

---

## Cómo lo consume un LLM

El consumidor pega el JSON de la collection en su chat (Claude/GPT/etc) y dice:

> "Tengo esta API. Genérame el cliente TypeScript para consumir el endpoint 04 con los params correctos."

El LLM lee:
- URL y método
- Headers de auth
- Params con tipos y defaults (de las descriptions)
- Response shape (de los `response[].body`)
- Códigos de error posibles

Y genera código correcto **sin necesidad de leer el código del API**.

Mismo flujo para:
- "Genera tests E2E"
- "Genera mocks para mi UI"
- "Genera el OpenAPI YAML"
- "Convierte a SDK Python"

---

## Convenciones equipo

### Nomenclatura collection

```
postman-<proyecto>-<ambiente>-<tipo>.json

Ejemplos:
postman-col-satelites-qa-rest-api.json
postman-col-satelites-prod-rest-api.json
```

### Versionado

Cada cambio breaking (delete endpoint, rename campo, cambio tipo) → bump versión en `info.name`:

```
"name": "Col Satelites QA — REST API v1"
"name": "Col Satelites QA — REST API v2"  ← breaking change
```

Cambios non-breaking (nuevo endpoint, nuevo campo opcional) → no bump, solo agregar.

### Variables collection

Estandarizar:

| Variable | Uso |
|----------|-----|
| `BASE` | Base URL principal (API Gateway) |
| `BASE_CUSTOM` | Custom domain alternativo |
| `API_KEY` | Header x-api-key |
| `JWT` | Si hay endpoints autenticados con JWT |

### Estructura `description` por endpoint

```markdown
## <Título descriptivo>

<1-2 líneas de qué hace>

### Origen
- BD: <nombre_db>
- SP: <schema.nombre_sp>
- Params fijos (no expuestos): ...

### Parámetros
| Param | Tipo | Req | Default | Descripción |
|-------|------|:---:|---------|-------------|

### Response 200
```json
{ ... }
```

### Response 400/500
```json
{ ... }
```

### Estado <ambiente> (<fecha>)
✓ / ✗ <notas>

### Migrado desde (si aplica)
<sistema legacy>
```

---

## Checklist antes de compartir collection

- [ ] Todos los endpoints tienen `description` con markdown completo
- [ ] Cada query param tiene `description` y `disabled: true` si es opcional
- [ ] Cada request tiene mínimo 1 `response` happy path
- [ ] Cada request con auth tiene 1 `response` 401/403
- [ ] Cada request con DB tiene 1 `response` 500 (error típico)
- [ ] `info.description` resume: ambiente, infra, auth, endpoints, errores comunes
- [ ] Variables `BASE`, `API_KEY` definidas en `variable[]`
- [ ] JSON valida con `python -m json.tool`
- [ ] Importable en Postman sin errores

---

## Anti-patterns a evitar

### ❌ "Te paso el link de Postman cloud"

Problema: depende de membresía workspace, se rompe si rota acceso, no es git-trackable.

✅ **Hacer:** exportar JSON, subir al repo, compartir link al archivo en GitHub.

### ❌ Collection con solo URLs

```json
{"url": "https://api/health", "method": "GET"}
```

Problema: consumidor tiene que adivinar params, headers, shape de respuesta.

✅ **Hacer:** description + responses con ejemplos reales.

### ❌ Doc API en Confluence/Notion + collection minimal

Problema: dos fuentes de verdad, una se desactualiza, el LLM solo ve una.

✅ **Hacer:** collection enriquecida = única fuente para integraciones. Confluence/Notion solo para arquitectura/decisiones.

### ❌ Compartir credenciales en plain text en `info.description`

Problema: si la collection se filtra → API Key expuesta.

✅ **Hacer:** API Key en `variable[]` con valor placeholder + doc separada con el valor real (acceso restringido).

> En este proyecto QA expusimos la API Key porque es ambiente de pruebas internas, no producción.

---

## Workflow real ejemplo (este proyecto)

```
1. Stakeholder pide: "Necesito ver acumulación de lotería"
2. Spec: docs/specs/<feature>/spec-loteria-acumulacion.md
   - Define endpoint /api/reportes/loteria/acumulacion
   - Define query params (idDetalle req, otros opt)
   - Define response shape (LoteriaAcumulacionItem)
3. Test plan: docs/test-plans/<feature>/test-plan.md
4. RED: tests/WebSol.IntegrationTests/LoteriaAcumulacionTests.cs (falla)
5. GREEN: src/Modules/WebSol/Features/GetLoteriaAcumulacion/* (pasa)
6. Endpoint con WithDescription completo en src/Api/Endpoints/WebSolEndpoints.cs
7. Update Postman collection con request enriquecido
8. PR review → merge
9. Deploy QA → smoke test con collection
10. Compartir collection JSON con consumidor
11. Consumidor importa → integra → no pregunta nada
```

---

## Stack que soporta esto

| Capa | Herramienta |
|------|-------------|
| Spec | Markdown en `docs/specs/` |
| Test plan | Markdown en `docs/test-plans/` |
| TDD | xUnit + FluentAssertions + Moq |
| Endpoint metadata | Minimal API + Scalar (`/scalar/v1`) |
| OpenAPI | Auto-generado por ASP.NET Core 10 |
| Collection | Postman v2.1 JSON, en `docs/specs/deploy/` |
| LLM consumo | Cualquiera con context window decente |

---

## Referencias en este repo

- Endpoints REST QA: [`deploy/endpoints-rest-api-qa.md`](deploy/endpoints-rest-api-qa.md)
- Postman collection enriquecida: [`deploy/postman-col-satelites-qa-rest-api.json`](deploy/postman-col-satelites-qa-rest-api.json)
- Plantilla deploy AWS (SDD): [`deploy/plantilla-despliegue-aws.md`](deploy/plantilla-despliegue-aws.md)
- Plan custom domain (SDD): [`deploy/archive/EXEC-2026-04-28-fase4-custom-domain-qa.md`](deploy/archive/EXEC-2026-04-28-fase4-custom-domain-qa.md)
