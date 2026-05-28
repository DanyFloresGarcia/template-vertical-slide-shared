# Spec: Runbook Plataforma — Col Satélites Integración

**Owner:** Jack Aguilar (jaaguilar@acity.com.pe)
**Audiencia:** Equipo Plataforma AWS (entrega vía Dany Flores)
**Formato entrega:** PDF
**Fecha:** 2026-05-04
**Estado:** 🚧 En desarrollo

---

## Qué

Documento consolidado PDF entregable a Plataforma para operación, soporte L2/L3 y respuesta a incidentes del API Col Satélites Integración desplegado en AWS QA Cloud.

## Por qué

- Dany solicitó documentación despliegue (Slack 2026-05-04 8:43pm) — equipos previos demoraron pases o hicieron rollback por falta de doc.
- Plataforma necesita single-source-of-truth: arquitectura, runbooks, troubleshooting, contactos.
- Evitar sorpresas en pase a Producción.
- Cumplir lineamiento Dany (`ExamplePlantillaDespliegue.md`) con desviaciones justificadas.

## Alcance

**IN:**
- Runbook deploy + rollback
- Diagramas infra AWS, network topology, componentes lógicos
- Sequence deploy + rollback
- Inventario recursos AWS reales (IDs, ARNs, URLs)
- Troubleshooting + lecciones
- Contactos escalamiento
- Anexos (Postman, endpoints, env vars)

**OUT:**
- Código fuente o lógica negocio (referencia repo, no detalle)
- ETL bloqueadores (MillonCity gap, tarjeta vacía) — tickets aparte
- Producción (TBD post-cert QA)

---

## Estructura runbook

`docs/specs/deploy/runbook-plataforma-v1.md` (consolidado, exportable PDF):

| § | Sección | Origen |
|---|---|---|
| 1 | Resumen ejecutivo (1 pág) | Nuevo |
| 2 | Arquitectura (diagramas 1-3 embed) | Nuevos drawio |
| 3 | Inventario recursos AWS | `plantilla-despliegue-aws.md` |
| 4 | Runbook Deploy (diagrama 4 + pasos) | `README.md` flujo + Mermaid |
| 5 | Runbook Rollback (diagrama 5 + pasos) | Nuevo + Mermaid |
| 6 | Troubleshooting | `plantilla-despliegue-aws.md` lecciones |
| 7 | Contactos / escalamiento | Nuevo |
| 8 | Anexos | Postman v3, endpoints-rest-api-qa.md, env vars |
| 9 | Checklist pre-pase plataforma | Nuevo |

---

## Diagramas (5)

| # | Diagrama | Tool | Output | Ubicación |
|---|---|---|---|---|
| 1 | Infra Deploy AWS (request flow Internet→API GW→VPC Link→ALB→ECS→DB/Secrets) | drawio MCP | SVG + PNG | `docs/architecture/diagrams/deploy/01-infra-aws.{svg,png}` |
| 2 | Network Topology (VPC, subnets privadas, SG, sin IP pública) | drawio MCP | SVG + PNG | `docs/architecture/diagrams/deploy/02-network.{svg,png}` |
| 3 | Componentes Lógicos (Hosts → Modules → Shared) | drawio MCP | SVG + PNG | `docs/architecture/diagrams/deploy/03-componentes.{svg,png}` |
| 4 | Sequence Deploy Pipeline | Mermaid inline | embed markdown | `runbook-plataforma-v1.md` §4 |
| 5 | Sequence Rollback | Mermaid inline | embed markdown | `runbook-plataforma-v1.md` §5 |

Reutilizar (anexo §8): `docs/architecture/diagrams/DM Sistemas Satelites-AS IS General.drawio.svg` (referencia contexto negocio).

---

## Contactos / escalamiento

| Rol | Nombre | Cuándo escalar |
|---|---|---|
| **Owner técnico / SE** | **Jack Aguilar** (jaaguilar@acity.com.pe) | TODO incidente — primer contacto |
| LT / Coordinación | Dany Flores | Bloqueos cross-equipo, pases |
| DBA | Cafu | Permisos DB, performance SP, ETL |
| Upstream API | Maycol | `api-promociones-web` (etiquetas-invitado) |

Plataforma asigna su lado internamente.

---

## Plan ejecución (6 fases)

```
FASE 0: Setup
  └── verificar drawio MCP activo

FASE 1: Diagramas
  ├── Diagrama 1: Infra AWS (drawio)
  ├── Diagrama 2: Network topology (drawio)
  ├── Diagrama 3: Componentes lógicos (drawio)
  ├── Diagrama 4: Sequence deploy (Mermaid)
  └── Diagrama 5: Sequence rollback (Mermaid)

FASE 2: Consolidar runbook
  └── docs/specs/deploy/runbook-plataforma-v1.md

FASE 3: Review agente
  └── architect (Opus) audita completitud + gaps

FASE 4: Iterar feedback
  └── corregir gaps + re-export

FASE 5: Export PDF
  └── pandoc → runbook-plataforma-v1.pdf

FASE 6: Entrega
  ├── PDF → drive Dany
  ├── markdown source → repo (committed)
  └── SVGs → docs/architecture/diagrams/deploy/
```

---

## Agentes

| Agente | Modelo | Effort | Uso |
|---|---|---|---|
| **planner** (este turno) | Opus 4.7 | high | Spec + test plan ya redactado |
| **doc-updater** (Fase 2) | Sonnet 4.6 | medium | Consolidar runbook desde docs existentes |
| **architect** (Fase 3) | Opus 4.7 | high | Audit completitud + gaps plataforma |
| **general-purpose** (Fase 4-5 opcional) | Sonnet 4.6 | low | PDF export + verificación render |

drawio MCP usado directo (no agente) — interactivo Fase 1.

---

## Acceptance criteria

1. PDF generado sin errores Pandoc
2. 5 diagramas renderizan correctamente embed PDF
3. Todo recurso AWS mencionado verificable via `aws describe-*` (IDs reales)
4. Endpoints doc match Postman v3 (8 endpoints)
5. architect agent score >= 8/10 completitud
6. Checklist §9 cubre: deploy, rollback, troubleshooting, escalamiento
7. Contactos sin Jack Aguilar → FAIL
8. Sin secretos en plaintext (passwords, API keys reales) → FAIL

---

## Riesgos

| Riesgo | Mitigación |
|---|---|
| drawio MCP no genera AWS icons correctos | Fallback Mermaid AWS shapes |
| Pandoc no renderiza SVG → PDF | Convertir SVG → PNG antes embed |
| architect detecta gap crítico (DNS, alarms) | Fase 4 iterativa, max 2 ciclos |
| Cambios infra mientras se documenta | Snapshot 2026-05-04, congelar |

---

## Estimación

| Fase | Turnos | Tiempo activo |
|---|---|---|
| 0 — Setup | 1 | 5 min |
| 1 — Diagramas | 3-4 | 30-45 min |
| 2 — Consolidar | 1 | 15-20 min |
| 3 — Review architect | 1 | 10 min |
| 4 — Iterar | 1-2 | 15-30 min |
| 5 — PDF export | 1 | 10 min |
| 6 — Entrega | 1 | 5 min |
| **Total** | **9-11 turnos** | **~1.5-2 horas** |

---

## Referencias

- Lineamientos LT: `docs/specs/ExamplePlantillaDespliegue.md`
- Plantilla actual: `docs/specs/deploy/plantilla-despliegue-aws.md`
- Snapshot vivo: `docs/specs/deploy/estado-deploy-aws.md`
- Postman v3: `docs/specs/deploy/postman-col-satelites-qa-rest-api-v3.json`
- Endpoints QA: `docs/specs/deploy/endpoints-rest-api-qa.md`
- Análisis VPC Link: `docs/specs/deploy/analisis-vpclink-v2-rest-api.md`
- Solicitud Dany: Slack 2026-05-04 8:43pm-8:47pm
