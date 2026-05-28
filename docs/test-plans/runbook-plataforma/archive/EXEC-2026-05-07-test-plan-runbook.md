# Test Plan — Runbook Plataforma

Spec: [`../../specs/runbook-plataforma/spec-runbook-plataforma.md`](../../specs/runbook-plataforma/spec-runbook-plataforma.md)

---

## Estrategia

Doc TDD: definir validaciones ANTES de redactar. Cada acceptance criteria → test verificable.

Tests no son código xUnit — son checks manuales/scripted contra:
- Existencia archivos (Glob)
- Contenido archivos (Grep)
- Renderizado PDF (Pandoc exit code)
- Verificación AWS (aws describe-*)
- Audit architect agent (score numérico)

---

## Fases

| Fase | Estado | Validación |
|---|---|---|
| F0 — Setup | ⏳ | drawio MCP activo |
| F1 — Diagramas RED | ⏳ | 5 diagramas creados, archivos existen |
| F2 — Runbook RED | ⏳ | Markdown consolidado existe, secciones 1-9 presentes |
| F3 — Validaciones GREEN | ⏳ | Acceptance criteria 1-8 PASS |
| F4 — Architect review | ⏳ | Score >= 8/10 |
| F5 — PDF export GREEN | ⏳ | PDF generado, SVGs embebidos visibles |
| F6 — Entrega | ⏳ | PDF en drive + commit repo |

---

## Tabla tests

### F0 — Setup

| ID | Test | Cómo | Estado |
|---|---|---|---|
| RP-S01 | drawio MCP activo | `claude mcp list \| grep drawio` | ⏳ |
| RP-S02 | Pandoc instalado | `pandoc --version` | ⏳ |
| RP-S03 | Carpetas destino existen | `Glob docs/architecture/diagrams/deploy/` | ⏳ |

### F1 — Diagramas

| ID | Test | Cómo | Estado |
|---|---|---|---|
| RP-D01 | Diagrama 1 Infra AWS existe | `Glob docs/architecture/diagrams/deploy/01-infra-aws.svg` | ⏳ |
| RP-D02 | Diagrama 2 Network existe | `Glob 02-network.svg` | ⏳ |
| RP-D03 | Diagrama 3 Componentes existe | `Glob 03-componentes.svg` | ⏳ |
| RP-D04 | Diagrama 4 Mermaid embed runbook | `Grep "sequenceDiagram" runbook §4` | ⏳ |
| RP-D05 | Diagrama 5 Mermaid embed runbook | `Grep "sequenceDiagram" runbook §5` | ⏳ |
| RP-D06 | SVGs renderizan sin error | abrir browser local | ⏳ |

### F2 — Runbook estructura

| ID | Test | Cómo | Estado |
|---|---|---|---|
| RP-R01 | runbook-plataforma-v1.md existe | `Glob docs/specs/deploy/runbook-plataforma-v1.md` | ⏳ |
| RP-R02 | Sección 1 Resumen ejecutivo | `Grep "^## 1\."` | ⏳ |
| RP-R03 | Sección 2 Arquitectura | `Grep "^## 2\."` | ⏳ |
| RP-R04 | Sección 3 Inventario AWS | `Grep "^## 3\."` | ⏳ |
| RP-R05 | Sección 4 Runbook Deploy | `Grep "^## 4\."` | ⏳ |
| RP-R06 | Sección 5 Runbook Rollback | `Grep "^## 5\."` | ⏳ |
| RP-R07 | Sección 6 Troubleshooting | `Grep "^## 6\."` | ⏳ |
| RP-R08 | Sección 7 Contactos | `Grep "^## 7\."` | ⏳ |
| RP-R09 | Sección 8 Anexos | `Grep "^## 8\."` | ⏳ |
| RP-R10 | Sección 9 Checklist pre-pase | `Grep "^## 9\."` | ⏳ |

### F3 — Acceptance criteria

| ID | Test | Cómo | Estado |
|---|---|---|---|
| RP-A01 | Pandoc PDF sin error | exit code 0 | ⏳ |
| RP-A02 | Diagramas embed PDF | inspección visual PDF | ⏳ |
| RP-A03 | Recursos AWS verificables | spot-check 5 recursos vs `aws describe-*` | ⏳ |
| RP-A04 | Endpoints match Postman v3 | diff endpoints doc vs collection | ⏳ |
| RP-A05 | architect score >= 8/10 | agente reporta score numérico | ⏳ |
| RP-A06 | Checklist §9 cubre 4 áreas | Grep "deploy", "rollback", "troubleshooting", "escalamiento" | ⏳ |
| RP-A07 | Jack Aguilar en §7 contactos | `Grep "Jack Aguilar" §7` | ⏳ |
| RP-A08 | Sin secretos plaintext | `Grep -E "(password\|x-api-key)\s*[:=]\s*[A-Za-z0-9]{20,}"` → 0 matches | ⏳ |

### F4 — Architect review

| ID | Test | Cómo | Estado |
|---|---|---|---|
| RP-AR01 | Architect ejecutado | log output agent | ⏳ |
| RP-AR02 | Gaps detectados listados | feedback estructurado | ⏳ |
| RP-AR03 | Score completitud >= 8/10 | reportado por agente | ⏳ |
| RP-AR04 | Gaps críticos resueltos | iteración Fase 4 | ⏳ |

### F5 — PDF export

| ID | Test | Cómo | Estado |
|---|---|---|---|
| RP-P01 | runbook-plataforma-v1.pdf existe | `Glob *.pdf` | ⏳ |
| RP-P02 | PDF tamaño > 100 KB | sanity check no vacío | ⏳ |
| RP-P03 | PDF abre sin error | viewer local | ⏳ |
| RP-P04 | TOC navegable | inspección | ⏳ |
| RP-P05 | Diagramas visibles | inspección visual | ⏳ |

### F6 — Entrega

| ID | Test | Cómo | Estado |
|---|---|---|---|
| RP-E01 | PDF subido drive Dany | confirmación visual | ⏳ |
| RP-E02 | Markdown commited repo | `git log --oneline` | ⏳ |
| RP-E03 | SVGs commited repo | `git log --oneline -- docs/architecture/diagrams/deploy/` | ⏳ |
| RP-E04 | Notificación Dany enviada | mensaje WhatsApp/Slack | ⏳ |

---

## Cobertura

- F0: 3 tests setup
- F1: 6 tests diagramas
- F2: 10 tests estructura
- F3: 8 acceptance criteria
- F4: 4 tests architect
- F5: 5 tests PDF
- F6: 4 tests entrega
- **Total: 40 tests**

Gate criteria: F3 + F4 + F5 todos PASS antes Fase 6 entrega.

---

## Rollback plan

Si plataforma rechaza doc:
1. Capturar feedback estructurado
2. Re-ejecutar Fase 3 architect con feedback
3. Iterar Fase 4 max 2 ciclos
4. Si persiste rechazo → escalar Dany (LT) revisión conjunta

Si Pandoc falla:
1. Convertir SVGs → PNGs (Inkscape o ImageMagick)
2. Re-export PDF
3. Si persiste → fallback Word export (`pandoc -o runbook.docx`)
