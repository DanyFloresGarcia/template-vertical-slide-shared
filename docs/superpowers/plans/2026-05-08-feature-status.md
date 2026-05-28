# Feature Status — Col.Satelites.Integration

**Actualizado**: 2026-05-08  
**PROD activo**: imagen `ecr-col-satelite-api_integracion:1.0.2` (us-east-1)  
**Regla**: nada a `main` / `develop` sin confirmación explícita.

---

## Estado por feature × rama

| Feature | Endpoint | `main` | `hotfix` (remote ✓) | `report-millioncity-clean` | PROD 1.0.2 |
|---------|----------|--------|---------------------|---------------------------|-----------|
| GetLoteriaAcumulacion | `GET /api/reportes/loteria/acumulacion` | ⚠️ parcial¹ | ✅ | ✅ | ✅ live |
| GetSorteoAcumulacion | `GET /api/reportes/sorteo/acumulacion` | ❌ | ✅ | ✅ | ✅ live |
| GetPromocionResultado | `GET /api/reportes/sorteo/resultado` + `/loteria/resultado` | ❌ | ✅ | ✅ | ✅ live |
| ListarEjecutivosCartera | `GET /api/websol/ejecutivos-cartera` | ❌ | ✅ | ✅ | ✅ live |
| GetEtiquetasInvitado | `GET /api/websol/invitados/{id}/etiquetas` | ❌ | 🔒 flag=false | ✅ code+QA | 🔒 disabled |
| GetPuntosInvitado | `GET /api/websol/invitados/{id}/puntos` | ❌ | 🔒 flag=false | ❌ | 🔒 disabled |
| IngestData (ETL) | SQS Lambda | ❌ | ✅ | ✅ | ✅ live² |

¹ `main` tiene solo el primer commit de loteria-acumulacion (arquitectura vieja, sin multi-DB, sin feature flags).  
² ETL Lambda — no tiene endpoint HTTP; corre en AWS Lambda separado.

---

## Qué tiene cada rama (código `src/`)

### `main` — STALE
3 commits históricos. Arquitectura pre-modular. **No refleja PROD.**

### `hotfix/feature-flags-prod-disable` — BASE DE PROD
Todo lo que corre en PROD 1.0.2 + commits docs/tooling de hoy (sin cambios `src/`).  
**13 commits pusheados a origin. PR pendiente de apertura → main.**

Código `src/` destacado:
- `4ae3e31` — feature flags gate (EnableEtiquetasInvitado/EnablePuntosInvitado → false)
- `acdab40` — puntos endpoint (gated, no activo PROD)
- `0a70103` — fix ext_api → ext-api URL upstream
- `e69af2e` — etiquetas endpoint (gated, no activo PROD)
- `f448c8e` — refactor WebSolConnectionFactory
- `d20249b` — ejecutivos-cartera + SpSchemaOptions
- `appsettings.Production.json` — secrets por nombre (no ARN), feature flags ambos false

### `origin/feature/report-millioncity-clean` — REMOTE ONLY, sin local
Base: `60b6da4` (security scrub). Solo docs/Postman, sin cambios `src/` propios.  
Tiene: colección Postman v3 con etiquetas + QA tooling.

---

## ECR images (us-east-1)

| Tag | Construida desde | Estado |
|-----|-----------------|--------|
| `1.0.0` | main (viejo) | archivada |
| `1.0.1` | hotfix (feature flags básico) | archivada |
| `1.0.2` | hotfix (+ IAM fix + secrets nombre) | **PROD activo** |
| `1.0.3` | hotfix (misma base, build alternativo) | en ECR, no desplegada |

---

## Próximos pasos

| Paso | Acción | Rama | Pre-condición |
|------|--------|------|---------------|
| 1 | Abrir PR `hotfix` → `main` en Azure DevOps | hotfix | ✓ pusheado |
| 2 | Merge PR (confirmar OK) | — | revisión |
| 3 | `git branch -d feature/report-millioncity` | local | post-merge |
| 4 | Nueva rama para habilitar etiquetas+puntos+secrets | desde `main` post-merge | paso 2 |
| 5 | TDD: spec + test-plan antes de código | nueva rama | paso 4 |

---

## Leyenda

| Símbolo | Significado |
|---------|------------|
| ✅ | Implementado y activo |
| 🔒 | Implementado, deshabilitado por feature flag |
| ⚠️ | Parcial / arquitectura vieja |
| ❌ | No existe en esta rama |
