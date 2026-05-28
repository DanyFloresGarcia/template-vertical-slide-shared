# Plan: Git Surgery — Cierre hotfix + limpieza de ramas

**Fecha**: 2026-05-08  
**Rama activa**: `hotfix/feature-flags-prod-disable`  
**Modelo**: Claude Opus (plan mode)

---

## Estado inicial

```
main
 └─ hotfix/feature-flags-prod-disable   ← activa
      8 commits sin push a origin
      Archivos pendientes de commit (ver Fase 1)

 └─ feature/report-millioncity          ← LOCAL ONLY, historial sucio (creds expuestas)
      Código puntos superseded por hotfix
      Commits limpios post-60b6da4 ya absorbidos en hotfix

origin/feature/report-millioncity-clean ← REMOTE ONLY, sin local
      Solo docs/Postman, sin src/ code
      Base limpia desde 60b6da4 (security scrub)
```

### Ramas del equipo (NO tocar)
`develop`, `feature/etl-insert-executive`, `feature/etl-labels-crm`

---

## Objetivo

1. Commitear pendientes en `hotfix` → push → PR → merge a `main` (PROD)
2. Eliminar `feature/report-millioncity` local (historial sucio, código superseded)
3. Crear `feature/invitados-enable-flags` desde `hotfix` como base de próximas features

---

## Fase 1 — Commits pendientes en hotfix

### Archivos a commitear (agrupados por concern)

| Grupo | Archivos | Descripción |
|-------|----------|-------------|
| A | `.claude/settings.json`, `.claude/settings.local.json` | Re-activar hook csharp-build + expand allowlist |
| B | `.claude/scripts/csharp-build.sh`, `.claude/scripts/tests/` | Hook hardening + suite de tests TAP |
| C | `docs/specs/deploy/**` (ver detalle) | Split runbook + archive v3 monolítico |
| D | `.pandoc/` | Templates pandoc para generación de PDFs del proyecto |

**Detalle Grupo C:**
```
staged:   docs/specs/deploy/equipo/runbook-equipo-inicio-rapido.md
          → docs/specs/deploy/archive/REF-formato-julio-etl-lambda.md
modified: docs/specs/deploy/README.md
modified: docs/specs/deploy/interno/estado-infra-aws.md
modified: docs/specs/deploy/plataforma/runbook-prod-plataforma-resumen.md
modified: docs/specs/deploy/plataforma/runbook-prod-plataforma-resumen.pdf
deleted:  docs/specs/deploy/plataforma/runbook-prod-plataforma.md
deleted:  docs/specs/deploy/plataforma/runbook-prod-plataforma.pdf
new:      docs/specs/deploy/plataforma/archive/   (runbook-prod-plataforma.md + .pdf)
new:      docs/specs/deploy/plataforma/runbook-prod/  (01 a 06 + README)
```

### Comandos — Commit A (settings)

```bash
git add .claude/settings.json .claude/settings.local.json
git commit -m "chore(.claude): re-habilitar hook csharp-build + expand allowlist sesiones"
```

### Comandos — Commit B (hook hardening)

```bash
git add .claude/scripts/csharp-build.sh .claude/scripts/tests/
git commit -m "chore(.claude): harden csharp-build hook — PID lock, sentinel, python3 fallback + tests TAP"
```

### Comandos — Commit C (deploy docs)

```bash
git add docs/specs/deploy/
git commit -m "docs(deploy): split runbook-prod en 6 secciones + archivar v3 monolítico"
```

### Comandos — Commit D (pandoc templates)

```bash
git add .pandoc/
git commit -m "chore(pandoc): templates eisvogel + CSS para generación runbooks PDF"
```

### Verificación post-commits

```bash
git log --oneline -12          # confirmar 4 commits nuevos encima de los 8 existentes
git status                     # debe quedar limpio
```

---

## Fase 2 — Push + PR → main

```bash
# Push los 12 commits (8 previos + 4 de Fase 1)
git push origin hotfix/feature-flags-prod-disable

# Crear PR (Azure DevOps — manual en el portal o via CLI si az está configurado)
# Título:  hotfix: feature flags PROD + docs deploy + claude tooling
# Target:  main
# Reviewers: según equipo
```

### Qué entra a main con este merge

| Feature | Estado en PROD |
|---------|---------------|
| `GET /api/reportes/loteria/acumulacion` | ✅ live |
| `GET /api/reportes/sorteo/acumulacion` | ✅ live |
| `GET /api/reportes/sorteo/resultado` | ✅ live |
| `GET /api/reportes/loteria/resultado` | ✅ live |
| `GET /api/websol/ejecutivos-cartera` | ✅ live |
| `GET /api/websol/invitados/{id}/etiquetas` | 🔒 feature flag `false` |
| `GET /api/websol/invitados/{id}/puntos` | 🔒 feature flag `false` |

---

## Fase 3 — Limpiar rama local sucia

**Precondición**: PR de Fase 2 mergeado (o al menos pushed — el código está seguro en remote).

```bash
# Verificar que no hay nada único en feature/report-millioncity
git log --oneline 60b6da4..feature/report-millioncity
# acdab40 y bca6118 (puntos) ya están en hotfix bajo feature flags
# Todos los commits post-60b6da4 absorbidos → seguro borrar

git branch -D feature/report-millioncity
```

---

## Fase 4 — Rama para próximas features

```bash
# Base: hotfix (tiene feature flags, puntos, etiquetas — todo gated)
git checkout -b feature/invitados-enable-flags origin/hotfix/feature-flags-prod-disable
# O si ya está en main post-merge:
# git checkout -b feature/invitados-enable-flags main
```

### Trabajo en esta rama

1. **Habilitar etiquetas** — `Features:EnableEtiquetasInvitado: true` en secret PROD + configurar `EtiquetasPromociones:BaseUrl`
2. **Habilitar puntos** — `Features:EnablePuntosInvitado: true` + configurar `PuntosInvitado` client options
3. **Secrets refactor enterprise** — separar API keys externas de DB secrets (base: ADR-007)
4. **Tests** — TDD obligatorio antes de código (specs + test-plan primero)

---

## Árbol final esperado

```
main  ← hotfix mergeado, PROD estable
 └─ feature/invitados-enable-flags  ← próximas features

origin/feature/report-millioncity-clean  ← ARCHIVADA (no mergeada, solo docs)
feature/report-millioncity               ← ELIMINADA LOCAL ✓
```

---

## Rollback

- Si PR a main genera problema: `git revert` del merge commit (no destructivo)
- `feature/report-millioncity` local borrado = irrecuperable sin reflog (48h window): `git reflog | grep report-millioncity`
- `.pandoc/` no es código de producción — borrar del repo no afecta runtime

---

## Resumen de comandos en orden

```bash
# Fase 1
git add .claude/settings.json .claude/settings.local.json
git commit -m "chore(.claude): re-habilitar hook csharp-build + expand allowlist sesiones"

git add .claude/scripts/csharp-build.sh .claude/scripts/tests/
git commit -m "chore(.claude): harden csharp-build hook — PID lock, sentinel, python3 fallback + tests TAP"

git add docs/specs/deploy/
git commit -m "docs(deploy): split runbook-prod en 6 secciones + archivar v3 monolítico"

git add .pandoc/
git commit -m "chore(pandoc): templates eisvogel + CSS para generación runbooks PDF"

# Fase 2
git push origin hotfix/feature-flags-prod-disable
# → Abrir PR en Azure DevOps: hotfix → main

# Fase 3 (post-push, idealmente post-merge)
git branch -D feature/report-millioncity

# Fase 4
git checkout -b feature/invitados-enable-flags origin/hotfix/feature-flags-prod-disable
```
