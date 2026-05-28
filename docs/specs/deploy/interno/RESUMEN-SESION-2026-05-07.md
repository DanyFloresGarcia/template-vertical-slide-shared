# Resumen sesión 2026-05-07 — Col Satélites Integración

**Autor:** Jack Aguilar | **Branch:** `hotfix/feature-flags-prod-disable`

---

## 1. Código — imagen 1.0.3

| Cambio | Archivo |
|--------|---------|
| Feature flags PROD deshabilitados (`EnableEtiquetasInvitado=false`, `EnablePuntosInvitado=false`) | `src/Api/appsettings.Production.json` |
| Secret PROD configurado (`secret-col-satelite-api_integracion_prod`) | `src/Api/appsettings.Production.json` |
| Imagen 1.0.3 pusheada ECR PROD us-east-1 | `ecr-col-satelite-api_integracion:1.0.3` |
| Imagen 1.0.3 pusheada ECR QA us-west-2 | `ecr-col-satelite-api-integracion:latest` |

---

## 2. Docs — reorganización completa

### 2.1 `docs/specs/deploy/` — reestructurado por audiencia

```
deploy/
├── plataforma/    runbook-prod-plataforma.md/pdf + resumen.md/pdf
├── equipo/        postman-vpcendpoint-*.json + postman-docker-local-*.json + runbook-equipo-inicio-rapido.md
├── interno/       estado-infra-aws.md + referencia-operaciones-internas.md + decision-vpclink-path-a.md + plantilla-despliegue-aws.md
└── archive/       +6 archivos SUPER archivados
```

### 2.2 Nuevas carpetas en `docs/`

| Carpeta | Contenido |
|---------|-----------|
| `docs/contexto/` | `pitch-deck.md`, `trazabilidad.md` |
| `docs/specs/metodologia/` | `metodologia-api-first-sdd.md`, `ExamplePlantillaDespliegue.md` |

### 2.3 Archivos archivados (contexto ya ejecutado)

| Origen | Destino |
|--------|---------|
| `requests/cartera/diag-iddetalle-1153.sql` | `archive/EXEC-2026-05-07-*` |
| `requests/cartera/fix-grant-sch-colsat-*.sql` | `archive/EXEC-2026-05-07-*` |
| `requests/cartera/solicitud-permisos-dba-qa-aws-homologacion.sql` | `archive/EXEC-2026-05-07-*` |
| `requests/cartera/README-entrega-cafu-qa-aws-homologacion.md` | `archive/EXEC-2026-05-07-*` |
| `specs/runbook-plataforma/` (2 archivos) | `archive/EXEC-2026-05-07-*` |
| `specs/etiquetas-invitado/plan-entrega-qa.md` | `archive/EXEC-2026-05-07-*` |
| `test-plans/etiquetas-invitado/handoff-qa.md` + `ids-qa.csv` | `archive/EXEC-2026-05-07-*` |
| `test-plans/docker/test-plan-docker.md` | `archive/EXEC-2026-05-07-*` |
| `test-plans/runbook-plataforma/test-plan.md` | `archive/EXEC-2026-05-07-*` |

### 2.4 Consolidaciones y renombrados

- `specs/db-prod-checklist/checklist-objetos-db-prod.md` → `specs/db/` (carpeta única eliminada)
- 6 archivos `DM Sistemas Satelites*.drawio.*` renombrados sin espacios
- 10+ archivos de deploy renombrados con naming por audiencia (`runbook-prod-plataforma`, `postman-vpcendpoint-*`, etc.)

### 2.5 Archivos nuevos de infraestructura docs

| Archivo | Propósito |
|---------|-----------|
| `docs/ROUTING.md` | Tabla de routing — dónde va cada tipo de doc |
| `CLAUDE.md` | +1 línea apuntando a `docs/ROUTING.md` |
| `.gitignore` | +`.claude/settings.local.json` |

### 2.6 Limpieza raíz

- `r.txt` eliminado (contenía password en texto plano)
- `.claude/settings.local.json` des-trackeado de git

---

## 3. Diagnóstico PROD — root cause confirmado

**Evidencia:** `docs/specs/deploy/archive/EVIDENCE-2026-05-07-iam-diagnosis/README.md`

| Síntoma | Causa | Fix |
|---------|-------|-----|
| `/health` → 200, todos los endpoints → 500 | Task Role sin `secretsmanager:GetSecretValue` sobre secret PROD us-east-1 | Policy inline en `role-col-prod-ecs-satelites_api_integracion` |

**Policy JSON lista para Plataforma:**
```json
{
  "Version": "2012-10-17",
  "Statement": [{
    "Effect": "Allow",
    "Action": "secretsmanager:GetSecretValue",
    "Resource": "arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-*"
  }]
}
```

---

## 4. Para Drive — subir hoy

| Archivo | Carpeta Drive sugerida |
|---------|----------------------|
| `deploy/plataforma/runbook-prod-plataforma.pdf` | `Plataforma/Deploy PROD/` |
| `deploy/plataforma/runbook-prod-plataforma-resumen.pdf` | `Plataforma/Deploy PROD/` |
| `deploy/equipo/postman-vpcendpoint-qa-prod-v1.0.3.json` | `Equipo/Postman/` |
| `deploy/equipo/postman-docker-local-v1.0.3.json` | `Equipo/Postman/` |
| `deploy/archive/EVIDENCE-2026-05-07-iam-diagnosis/README.md` | `Plataforma/Deploy PROD/Evidencia IAM/` |

---

## 5. Entregas mañana

| Para quién | Qué | Cómo |
|------------|-----|------|
| **Angelo / Plataforma** | Diagnóstico IAM + policy JSON + force-new-deployment | Email / ticket con `EVIDENCE-*-iam-diagnosis/README.md` |
| **Compañeros equipo** | Postman collections para probar QA y PROD | Compartir `equipo/postman-*.json` via Drive o chat |
| **Cafu (DBA)** | GRANTs PROD pendientes (SPs + tablas) | Coordinar — `docs/scripts/cartera/aws-reset/` listos |

---

## 6. Pendiente técnico post-fix Plataforma

1. Plataforma aplica policy IAM
2. Plataforma hace `force-new-deployment` ECS PROD
3. Jack corre smoke test con `equipo/postman-vpcendpoint-qa-prod-v1.0.3.json` carpeta PROD
4. Si pasa → Cafu aplica GRANTs en servidor PROD
5. Re-smoke test completo
6. PROD certificado ✅
