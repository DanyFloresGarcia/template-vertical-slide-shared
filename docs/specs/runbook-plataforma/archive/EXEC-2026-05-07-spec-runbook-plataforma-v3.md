# SDD — Runbook PROD v3.0 + Actualización proyecto

> **Para**: Claude Code (Opus 4.7, agente terminal)
> **De**: Jack Aguilar | 2026-05-06
>
> **ROL**: DevOps engineer senior. Meticuloso con nombres, puertos, ARNs.
> Si detectas inconsistencias entre este SDD y archivos del proyecto → STOP y reportar.

---

## CONVENCIÓN NOMENCLATURA PROD

```
{servicio}-{vertical}-{producto}-{nombre_personalizado}
```

Guiones separan segmentos. Underscores dentro de nombre_personalizado (incluyendo sufijo entorno).
vertical=`col` | producto=`satelite` | nombre=`api_integracion` o `api_integracion_prod`

### Prefijos

| Tipo | Prefijo | Tipo | Prefijo |
|------|---------|------|---------|
| ECS Cluster | `ecscluster` | API Gateway | `apigw` |
| ECS Task Def | `ecstskdef` | Usage Plan | `usageplan` |
| ECS Service | `ecsserv` | API Key | `apikey` |
| ECR | `ecr` | SNS | `sns` |
| Container | `contenedor` | TG | `tg` |
| Secret | `secret` | ALB | `alb` |
| VPC Link | `vpclink` | | |

### Nombres PROD — owner técnico (Jack)

| Recurso | Nombre |
|---------|--------|
| Secret | `secret-col-satelite-api_integracion_prod` |
| ECR | `ecr-col-satelite-api_integracion` |
| ECS Cluster | `ecscluster-col-satelite-api_integracion` |
| Task Def | `ecstskdef-col-satelite-api_integracion` |
| ECS Service | `ecsserv-col-satelite-api_integracion` |
| Container | `contenedor-col-satelite-api_integracion` |
| ALB | `alb-col-satelite-api_integracion` |
| TG | `tg-col-satelite-api_integracion` |
| VPC Link | `vpclink-col-satelite-api_integracion` |
| API Gateway | `apigw-col-satelite-api_integracion` |
| Usage Plan | `usageplan-col-satelite-api_integracion_prod` |
| API Key | `apikey-col-satelite-api_integracion_prod` |
| Custom Domain | `api-integraciones-satelites.casinoatlanticcity.com` |
| SNS | `sns-col-satelite-api_integracion_alarms` |
| CW Log ECS | `/ecs/ecstskdef-col-satelite-api_integracion` (confirmar con Angelo) |
| CW Log APIGW | `/aws/apigateway/apigw-col-satelite-api_integracion` (confirmar con Angelo) |

### Nombres PROD — owner Plataforma (Angelo define)

Estos recursos los crea y nombra Angelo. Usar placeholders en el runbook:

| Recurso | Placeholder | Permisos requeridos (documentar en runbook para Angelo) |
|---------|-------------|--------------------------------------------------------|
| Execution Role | `<EXECUTION_ROLE_ARN>` | `ecr:Get*`, `ecr:BatchGet*`, `ecr:BatchCheck*`, `secretsmanager:GetSecretValue` sobre secret PROD, `logs:CreateLogStream`, `logs:PutLogEvents` + `AmazonECSTaskExecutionRolePolicy` |
| Task Role | `<TASK_ROLE_ARN>` | Vacío (app NO llama AWS SDK fuera del startup) |
| SG ECS | `<SG_ID_PROD>` | Inbound TCP 8080 desde SG ALB. Outbound TCP 443 (ECR/Secrets/CW), TCP 1492 (DB) |
| SG ALB | `<SG_ALB_PROD>` | Inbound TCP 80 desde VPC CIDR |
| VPC | `<VPC_ID_PROD>` | Angelo asigna |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` | Angelo asigna |

### Puertos — DECISIÓN FINAL

```
Internet → ALB listener HTTP:80 → Target Group:8080 → Container:8080
```

| Capa | Puerto | Razón |
|------|--------|-------|
| ALB Listener | `80` | Puerto externo facing (Dany OBS-10) |
| Target Group | `8080` | Puerto interno hacia container |
| Container | `8080` | Non-root (`appuser`). Puertos <1024 requieren root o NET_BIND_SERVICE |
| ASPNETCORE_URLS | `http://+:8080` | Coincide con container port |
| Health check container | `curl -f http://localhost:8080/health` | Localhost dentro del container |
| Health check TG | `GET /health HTTP:8080` | ALB verifica target |
| SG inbound ECS | TCP 8080 | Desde SG del ALB |

> Las notas ‼️IMPORTANTE sobre puerto 8080 y non-root del v2 se MANTIENEN en el runbook v3.
> OBS-10 de Dany ("ponle el puerto 80") se refiere al ALB listener, NO al container.

### Valores confirmados

| Aspecto | Valor | Fuente |
|---------|-------|--------|
| Cuenta AWS | `426985588491` | Dany confirmó (misma QA/PROD) |
| Región PROD | `us-east-1` | Dany confirmó |
| Profile CLI | `JackAcity` | Jack confirmó |
| ECR URI | `426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion` | Dany compartió URL |
| Puerto container | `8080` | Non-root, igual que QA |
| Puerto ALB | `80` | Dany OBS-10 |
| ASPNETCORE_URLS | `http://+:8080` | Igual que QA |
| Dominio | `casinoatlanticcity.com` | Dany corrigió |
| FQDN API | `api-integraciones-satelites.casinoatlanticcity.com` | Dany definió |
| ACM cert | `*.casinoatlanticcity.com` | Derivado |
| Exposición | Pública vía Cloudflare + NAME on-premise | Dany indicó |
| DB Server | `172.31.103.188\RESET,1492` | v2 |
| DB User | `app_api_prmoc_satelites` (confirmar con DBA) | v2 |
| DBs | `bd_promocion_ejecucion`, `bd_promocion_resultado` | v2 |
| Schema | `sch_colsat` | v2 |
| Tag imagen | `1.0.0` (semver inmutable) | v2 |
| CPU/Mem | `1024/3072` | v2 |
| Desired tasks | `2` | v2 |
| Stage | `production` | v2 |
| Env var secret | `secret-col-satelite-api_integracion_prod` (nombre, NO ARN) | Dany corrigió |

---

## 20 OBSERVACIONES DANY — interpretación corregida

| # | Acción | Nota |
|---|--------|------|
| 1 | Eliminar §3.1 VPC | Angelo provee. Placeholders |
| 2 | Nota usuario DB único | Confirmar con DBA |
| 3-6 | Nomenclatura convención | ECR lo crea Angelo/Dany |
| 7-8 | Prefijos `ecscluster-`, `ecstskdef-` | |
| 9 | Env vars: nombre secret, no ARN | |
| 10 | **ALB listener 80, container 8080** | Reinterpretado: "puerto 80" = ALB, NO container |
| 11 | **TG puerto 8080** | Reinterpretado: ALB:80→TG:8080 |
| 12-17 | Nomenclatura convención | ALB, Service, VPC Link, APIGW, UsagePlan, APIKey |
| 18 | Dominio `casinoatlanticcity.com` | Cloudflare + NAME on-prem |
| 19 | Deploy: 4.1 Jack (ECR), 4.2 Angelo (ECS) | |
| 20 | Contingencia, NO rollback | Pre-pase |

---

## ESTRUCTURA RUNBOOK v3

```
1. Resumen ejecutivo
2. Arquitectura (diagrama con nombres PROD, puerto 80 ALB / 8080 container)
3. Provisioning paso a paso
   > ‼️ VPC/Subnets/SG/IAM Roles provee Angelo
   3.1  AWS Secrets Manager
   3.2  AWS IAM (solo permisos requeridos — Angelo crea y nombra los roles)
   3.3  Amazon ECR (Angelo/Dany crean repo — Jack sube imagen)
   3.4  Amazon ECS — Cluster
   3.5  Amazon ECS — Task Definition (puerto 8080, non-root)
   3.6  ALB (listener:80) + Target Group (port:8080)
   3.7  Amazon ECS — Service
   3.8  API Gateway — VPC Link v2
   3.9  API Gateway — REST API + API Key + Usage Plan
   3.10 ACM Certificate + Custom Domain (Cloudflare)
   3.11 CloudWatch — Log Groups + Alarmas
4. Deploy
   4.1  Jack — build + push ECR
   4.2  Angelo — deploy ECS (referencia)
5. Contingencia (desactivar Fargate, NO rollback)
6. Contactos
```

---

## COMANDOS CLI

```bash
# === 4.1 Jack ===
docker build -t col-satelites-integration:1.0.0 .

aws ecr get-login-password --region us-east-1 --profile JackAcity \
| docker login --username AWS --password-stdin \
  426985588491.dkr.ecr.us-east-1.amazonaws.com

docker tag col-satelites-integration:1.0.0 \
  426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0

docker push \
  426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0

# === 4.2 Angelo (referencia — su profile) ===
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --task-definition ecstskdef-col-satelite-api_integracion:<REV> \
  --force-new-deployment --region us-east-1

aws ecs wait services-stable \
  --cluster ecscluster-col-satelite-api_integracion \
  --services ecsserv-col-satelite-api_integracion \
  --region us-east-1

curl -i https://api-integraciones-satelites.casinoatlanticcity.com/health \
  -H "x-api-key: <API_KEY_PROD>"
```

---

## TAREAS CLAUDE CODE (orden estricto: T0 → T1 → T2 → T3 → T4)

### T0: Descubrimiento — mapear TODOS los archivos afectados

**Antes de modificar nada**, ejecutar grep completo del repo para encontrar TODA referencia
a naming viejo, dominio viejo, y valores que cambian para PROD.

```bash
echo "=========================================="
echo "T0: DESCUBRIMIENTO COMPLETO DEL REPOSITORIO"
echo "=========================================="

echo ""
echo "=== 1. Naming viejo: api-integracion (guion) en archivos NO-QA ==="
grep -rn "api-integracion" . --include="*.md" --include="*.json" --include="*.cs" --include="*.yml" --include="*.yaml" --include="*.env*" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/" \
  | grep -v "runbook-plataforma-v1" | grep -v "estado-deploy-aws" | grep -v "analisis-vpclink"

echo ""
echo "=== 2. Dominio viejo: acity.com.pe ==="
grep -rn "acity\.com\.pe" . --include="*.md" --include="*.json" --include="*.cs" --include="*.yml" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/" \
  | grep -v "runbook-plataforma-v1"

echo ""
echo "=== 3. Secret name viejo: secret-col-satelite-api-integracion (sin underscore) ==="
grep -rn "secret-col-satelite-api-integracion" . --include="*.md" --include="*.json" --include="*.cs" --include="*.yml" --include="*.env*" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/"

echo ""
echo "=== 3b. Guion dentro de nombre_personalizado (correcto: api_integracion_prod, api_integracion_alarms) ==="
echo "    Busca: integracion-prod, integracion-alarms, api-integracion_prod (cualquier guion dentro del segmento)"
grep -rn "integracion-prod\|integracion-alarms\|integracion-qa\|api-integracion_" . --include="*.md" --include="*.json" --include="*.cs" --include="*.yml" --include="*.env*" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/" \
  | grep -v "runbook-plataforma-v1" | grep -v "estado-deploy-aws"

echo ""
echo "=== 4. ECR repo viejo: ecr-col-satelite-api-integracion (sin underscore) ==="
grep -rn "ecr-col-satelite-api-integracion" . --include="*.md" --include="*.json" --include="*.cs" --include="*.yml" --include="*.env*" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/"

echo ""
echo "=== 5. Prefijos QA: ecs-col-satelite-cluster-, task-col-satelite-, svc-col-satelite- ==="
grep -rn "ecs-col-satelite-cluster-\|task-col-satelite-\|svc-col-satelite-" . --include="*.md" --include="*.json" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/" \
  | grep -v "runbook-plataforma-v1" | grep -v "estado-deploy-aws" | grep -v "ADR-001"

echo ""
echo "=== 6. Config files: appsettings*.json con secret names ==="
find . -name "appsettings*.json" -not -path "*/bin/*" -not -path "*/obj/*" | while read f; do
  echo "--- $f ---"
  grep -n "secret\|Secret\|SECRET" "$f" 2>/dev/null || echo "  (no secret refs)"
done

echo ""
echo "=== 7. Docker/compose: puertos y env vars ==="
for f in Dockerfile docker-compose.yml docker-compose.*.yml .env.example .env.template; do
  [ -f "$f" ] && echo "--- $f ---" && grep -n "8080\|ASPNETCORE\|secret\|SECRET\|ecr-col\|ECR" "$f" 2>/dev/null
done

echo ""
echo "=== 8. Postman collections ==="
find . -name "*.json" -path "*/deploy/*" -not -path "*/bin/*" | while read f; do
  echo "--- $f ---"
  grep -c "acity\|api-integracion" "$f" 2>/dev/null || echo "  (clean)"
done

echo ""
echo "=== 9. ADR-001 status actual ==="
head -5 docs/adr/ADR-001-naming-convention.md 2>/dev/null || echo "  NOT FOUND"

echo ""
echo "=========================================="
echo "ACCION: Revisar output arriba."
echo "- Hits en archivos QA legacy (v1, estado-deploy, ADR-001 body) → NO TOCAR"
echo "- Hits en archivos PROD o compartidos → AGREGAR A LISTA DE EDITS"
echo "- Hits en código fuente (.cs, .json config) → EVALUAR si es config QA o PROD"
echo "=========================================="
```

**Claude Code**: ejecutar T0, analizar output, y crear lista de archivos a modificar.
Si T0 encuentra archivos NO cubiertos por T1-T4, agregarlos como edits adicionales en T4.
Reportar al usuario la lista completa ANTES de ejecutar T1.

> **GATE**: No continuar a T1 hasta que el usuario confirme la lista de archivos afectados.
> Si T0 revela archivos inesperados (código fuente .cs con nombres hardcoded,
> configs con secrets viejos), STOP y discutir con usuario antes de editar.

---

### T1: Generar `docs/specs/deploy/runbook-plataforma-v3.md`

**Input**: `docs/specs/deploy/archive/2026-05-runbook-v2/runbook-plataforma-v2.md` + este SDD.
**Output**: `docs/specs/deploy/runbook-plataforma-v3.md`

Reglas:
- Estructura: sección ESTRUCTURA de este SDD
- Nombres: tabla maestra. IAM roles y SGs como placeholders con permisos documentados
- Puerto: container 8080, ALB 80, TG 8080. MANTENER notas non-root/8080
- Dominio: `casinoatlanticcity.com`. CERO `acity.com.pe`
- Env vars secret: nombre `secret-col-satelite-api_integracion_prod`, no ARN
- Deploy: 4.1 Jack / 4.2 Angelo
- Contingencia (desired=0), NO rollback
- v3.0, 2026-05-06, español, autocontenido

**Verificación**:
```bash
FILE=docs/specs/deploy/runbook-plataforma-v3.md
echo "=== Nombres v2 con guion (debe ser 0) ==="
grep -c "api-integracion[^_]" "$FILE" || true
echo "=== -prod con guion (debe ser 0, excepto --profile) ==="
grep "\\-prod" "$FILE" | grep -v "profile" | grep -v "aws-reset" | wc -l
echo "=== acity (debe ser 0) ==="
grep -c "acity" "$FILE" || true
echo "=== Puerto 80 en container/TG (debe ser 0 — solo ALB listener) ==="
grep -n "Container port.*80[^8]" "$FILE" || true
grep -n "Port.*80[^8]" "$FILE" | grep -iv "ALB\|listener" || true
echo "=== Nombres clave ==="
for name in "ecscluster-col-satelite-api_integracion" "ecstskdef-col-satelite-api_integracion" "ecsserv-col-satelite-api_integracion" "secret-col-satelite-api_integracion_prod" "casinoatlanticcity.com" "426985588491" "8080"; do
  count=$(grep -c "$name" "$FILE" 2>/dev/null || echo 0)
  echo "  $name: $count ocurrencias"
done
echo "=== Placeholders Angelo ==="
for ph in "<EXECUTION_ROLE_ARN>" "<TASK_ROLE_ARN>" "<SG_ID_PROD>" "<VPC_ID_PROD>"; do
  grep -c "$ph" "$FILE" 2>/dev/null || echo "  MISSING: $ph"
done
```

### T2: ADR-006 + actualizar ADR-001

**Crear** `docs/adr/ADR-006-naming-convention-prod-plataforma.md`:
```markdown
# ADR-006: Naming Convention PROD — Convención Plataforma

**Date:** 2026-05-06
**Status:** Accepted
**Deciders:** Dany Flores (LT), Jack Aguilar (SE)
**Supersedes:** ADR-001

## Context

ADR-001 definió `col-satelite-api-integracion` para QA (us-west-2) con prefijos ad-hoc.
Para Producción (us-east-1), Plataforma define convención formal.

## Decision

`{servicio}-{vertical}-{producto}-{nombre_personalizado}`

- Guiones separan segmentos. Underscores dentro de nombre_personalizado.
- vertical=col, producto=satelite, nombre=api_integracion o api_integracion_prod
- Prefijos: ecscluster, ecstskdef, ecsserv, ecr, contenedor, secret, alb, tg, vpclink, apigw, usageplan, apikey, sns
- IAM roles y SGs: nombrados por Plataforma (Angelo), no por owner técnico
- Ejemplo: `ecscluster-col-satelite-api_integracion`, `secret-col-satelite-api_integracion_prod`

## Consequences

- ADR-001 superseded (QA legacy inmutable)
- PROD sigue esta convención. IAM/SG delegados a Plataforma
- Docker image local: `col-satelites-integration` (ADR-001 vigente)
```

**Actualizar** ADR-001: `Status: Accepted` → `Status: Superseded by ADR-006`
**Actualizar** `docs/adr/README.md`: agregar fila ADR-006, actualizar ADR-001.

**Verificación**:
```bash
grep "Superseded" docs/adr/ADR-001-naming-convention.md || echo "FAIL"
test -f docs/adr/ADR-006-naming-convention-prod-plataforma.md || echo "FAIL"
grep "ADR-006" docs/adr/README.md || echo "FAIL"
```

### T3: CLAUDE.md y README.md (3 edits quirúrgicos cada uno)

**CLAUDE.md**:

1. Sección `## Commands`, bloque `# ECR (produccion)` → renombrar a `# ECR QA` y agregar debajo:
```bash
# ECR PROD (us-east-1, naming ADR-006)
aws ecr get-login-password --region us-east-1 --profile JackAcity | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-east-1.amazonaws.com
docker tag col-satelites-integration:1.0.0 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0
docker push 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0
```

2. Tabla `### Environments`, fila Producción:
`| Producción | 172.31.103.188\RESET,1492 (us-east-1) | \`sch_colsat\` (unificado) | \`secret-col-satelite-api_integracion_prod\` (ADR-006) |`

3. Sección `### Dockerfile`, después de `- Puerto: **8080**`:
`- Puerto PROD: **8080** container / **80** ALB (ver \`docs/specs/deploy/runbook-plataforma-v3.md\`)`

**README.md** — 3 edits adaptados a su estructura (NO es idéntica a CLAUDE.md):

1. Sección `### ECR (produccion)` → renombrar a `### ECR QA (us-west-2)` y agregar debajo nuevo bloque:
```markdown
### ECR PROD (us-east-1, naming ADR-006)

```bash
aws ecr get-login-password --region us-east-1 --profile JackAcity | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-east-1.amazonaws.com
docker tag col-satelites-integration:1.0.0 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0
docker push 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0
```
```

2. Tabla `### Environments`, fila Producción (misma que CLAUDE.md):
`| Producción | 172.31.103.188\RESET,1492 (us-east-1) | \`sch_colsat\` (unificado) | \`secret-col-satelite-api_integracion_prod\` (ADR-006) |`

3. Tabla Docker (sección `| Puerto | 8080 |`), agregar fila DEBAJO:
`| Puerto PROD | 8080 container / 80 ALB (ver runbook-plataforma-v3.md) |`

> **Nota**: README.md usa tablas donde CLAUDE.md usa bullets. Edit 3 aquí es una fila
> de tabla, no una línea de lista. Claude Code debe verificar el formato antes de editar.

**Verificación**:
```bash
grep "us-east-1" CLAUDE.md && grep "api_integracion_prod" CLAUDE.md || echo "FAIL CLAUDE.md"
grep "us-east-1" README.md && grep "api_integracion_prod" README.md || echo "FAIL README.md"
```

### T4: Aplicar hallazgos de T0 + verificación final repo completo

**4a. Editar archivos PROD** encontrados en T0 que no fueron cubiertos por T1-T3.
Reglas por tipo de archivo:

| Tipo | Qué cambiar | Qué NO cambiar |
|------|-------------|----------------|
| `appsettings.Production.json` | Secret name si referencia al viejo | `appsettings.Development.json` (QA) |
| `.env.example` / `.env.template` | Secret name, región si dice PROD | Valores QA (us-west-2) si coexisten |
| `docs/specs/deploy/*.md` (no v1) | Nombres PROD, dominio | v1, estado-deploy (QA), analisis-vpclink |
| `docs/guides/*.md` | Si referencia deploy PROD | Si solo habla de QA |
| `docs/requests/*.md` | Si referencia recursos PROD | Solicitudes QA históricas |
| Postman `.json` (PROD collection) | URLs, API key name | QA collection (v3 existente) |
| Código fuente `.cs` | Solo si tiene nombres hardcoded (no debería) | Config via DI/options pattern |
| `Dockerfile` | NO TOCAR (8080 correcto para ambos) | — |
| `docker-compose.yml` | NO TOCAR (QA local) | — |

**4b. Verificación final — repo completo (post T1-T3-T4a)**:
```bash
echo "=== VERIFICACIÓN FINAL ==="

echo "--- Naming viejo en archivos NO-QA-legacy (debe ser 0) ---"
HITS=$(grep -rn "api-integracion[^_]" . --include="*.md" --include="*.json" --include="*.cs" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/" \
  | grep -v "runbook-plataforma-v1" | grep -v "estado-deploy-aws" \
  | grep -v "analisis-vpclink" | grep -v "ADR-001" \
  | grep -v "spec-migracion\|spec-nuevos-sps\|spec-endpoint" \
  | wc -l)
echo "  Hits: $HITS (objetivo: 0)"

echo "--- acity.com.pe en archivos NO-QA-legacy (debe ser 0) ---"
HITS=$(grep -rn "acity\.com\.pe" . --include="*.md" --include="*.json" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/" \
  | grep -v "runbook-plataforma-v1" | grep -v "estado-deploy-aws" | grep -v "analisis-vpclink" | wc -l)
echo "  Hits: $HITS (objetivo: 0)"

echo "--- Guion dentro de nombre_personalizado: integracion-prod, api-integracion_ (debe ser 0) ---"
HITS=$(grep -rn "integracion-prod\|integracion-alarms\|api-integracion_" . --include="*.md" --include="*.json" --include="*.cs" \
  | grep -v node_modules | grep -v bin/ | grep -v obj/ | grep -v ".git/" \
  | grep -v "runbook-plataforma-v1" | grep -v "estado-deploy-aws" | wc -l)
echo "  Hits: $HITS (objetivo: 0)"

echo "--- ADR-001 superseded ---"
grep "Superseded" docs/adr/ADR-001-naming-convention.md && echo "  PASS" || echo "  FAIL"

echo "--- ADR-006 existe ---"
test -f docs/adr/ADR-006-naming-convention-prod-plataforma.md && echo "  PASS" || echo "  FAIL"

echo "--- CLAUDE.md tiene PROD ---"
grep -q "us-east-1" CLAUDE.md && grep -q "api_integracion_prod" CLAUDE.md && echo "  PASS" || echo "  FAIL"

echo "--- README.md tiene PROD ---"
grep -q "us-east-1" README.md && grep -q "api_integracion_prod" README.md && echo "  PASS" || echo "  FAIL"

echo "--- runbook v3 existe ---"
test -f docs/specs/deploy/runbook-plataforma-v3.md && echo "  PASS" || echo "  FAIL"
```

**NO TOCAR** (lista explícita de archivos QA legacy inmutables):
- `docs/specs/deploy/runbook-plataforma-v1.md`
- `docs/specs/deploy/estado-deploy-aws.md` (sección QA)
- `docs/specs/deploy/analisis-vpclink-v2-rest-api.md`
- `docs/specs/deploy/postman-col-satelites-qa-rest-api-v3.json`
- `docs/adr/ADR-001-naming-convention.md` (body — solo cambiar Status line)
- `docs/specs/cartera/*` (no tiene refs de infra AWS)
- `docs/scripts/*` (SQL scripts, no infra)

---

## CHECKLIST

### Pre-ejecución
- [ ] T0 ejecutado, output analizado
- [ ] Lista de archivos afectados reportada al usuario ANTES de editar
- [x] `docs/specs/deploy/archive/2026-05-runbook-v2/runbook-plataforma-v2.md` (archivado 2026-05, fue input para T1)

### Generación (T1)
- [ ] `runbook-plataforma-v3.md` existe
- [ ] Container=8080, ALB=80, TG=8080
- [ ] IAM roles como placeholders con permisos documentados
- [ ] SGs como placeholders con reglas documentadas
- [ ] Notas non-root/8080 MANTENIDAS
- [ ] Cuenta `426985588491` hardcoded
- [ ] Deploy 4.1 Jack / 4.2 Angelo. Contingencia §5
- [ ] Verificación grep T1 PASS

### ADR (T2)
- [ ] ADR-006 creado
- [ ] ADR-001 Status → Superseded by ADR-006
- [ ] `docs/adr/README.md` actualizado

### CLAUDE.md + README.md (T3)
- [ ] 3 edits quirúrgicos cada uno (ECR PROD, Environments, puerto)
- [ ] CERO secciones nuevas largas

### Repo completo (T4)
- [ ] Archivos encontrados en T0 procesados (PROD editados, QA no tocados)
- [ ] Verificación final repo: 0 hits naming viejo en archivos PROD
- [ ] Lista NO TOCAR respetada (v1, estado-deploy QA, ADR-001 body, cartera, scripts)
- [ ] Dockerfile y docker-compose NO modificados
