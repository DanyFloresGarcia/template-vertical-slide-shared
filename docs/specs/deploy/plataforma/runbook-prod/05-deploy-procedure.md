# 05 — Deploy Procedure

[← 04 CloudWatch](04-cloudwatch.md) · [→ 06 Contingencia](06-contingencia.md)

Deploy split en dos etapas por owner. Jack sube imagen a ECR; Plataforma (Angelo) ejecuta el rollout ECS.

---

## Jack — Build + Push ECR

```bash
# 1. Build imagen Docker (desde raíz del repo)
docker build -t col-satelites-integration:1.0.0 .

# 2. Login ECR
aws ecr get-login-password --region us-east-1 --profile JackAcity \
  | docker login --username AWS --password-stdin \
    426985588491.dkr.ecr.us-east-1.amazonaws.com

# 3. Tag + push (semver inmutable)
docker tag col-satelites-integration:1.0.0 \
  426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0

docker push \
  426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0

# 4. Verificar push
aws ecr describe-images \
  --repository-name ecr-col-satelite-api_integracion \
  --region us-east-1 --profile JackAcity \
  --query "imageDetails[?contains(imageTags, '1.0.0')].{tag:imageTags,digest:imageDigest,pushedAt:imagePushedAt}"
```

‼️ **IMPORTANTE:** Tag semver **inmutable** (`1.0.0`, `1.0.1`, etc.), NO `:latest`. Cada digest queda atado a una versión auditable.

---

## Angelo (Plataforma) — Deploy ECS

> Comandos ejecutados por Plataforma con su profile. Documentados para visibilidad y handoff.

```bash
# 5. Exportar task definition actual
aws ecs describe-task-definition \
  --task-definition ecstskdef-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile> \
  --query "taskDefinition" > taskdef-current.json

# Editar taskdef-current.json:
#   - Cambiar tag imagen a 1.0.<N>
#   - Eliminar campos read-only: revision, status, taskDefinitionArn,
#     requiresAttributes, compatibilities, registeredAt, registeredBy
#   - Guardar UTF-8 SIN BOM como taskdef-new.json

# 6. Registrar nueva task definition
aws ecs register-task-definition \
  --cli-input-json file://taskdef-new.json \
  --region us-east-1 --profile <plataforma-profile>

# 7. Update service
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --task-definition ecstskdef-col-satelite-api_integracion:<NEW_REV> \
  --force-new-deployment \
  --region us-east-1 --profile <plataforma-profile>

# 8. Esperar estabilidad
aws ecs wait services-stable \
  --cluster ecscluster-col-satelite-api_integracion \
  --services ecsserv-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile>

# 9. Verificar target health
aws elbv2 describe-target-health \
  --target-group-arn <TG_ARN_PROD> \
  --region us-east-1 --profile <plataforma-profile> \
  --query "TargetHealthDescriptions[*].{ip:Target.Id,state:TargetHealth.State}"
```

‼️ **IMPORTANTE — UTF-8 sin BOM:** `register-task-definition --cli-input-json file://...` falla con "Invalid JSON" si el archivo tiene BOM. PowerShell `Out-File -Encoding utf8` añade BOM. Usar:
```powershell
[System.IO.File]::WriteAllText("taskdef-new.json", $json, [System.Text.UTF8Encoding]::new($false))
```

---

## Smoke Test post-deploy

Desde dentro del VPC (requiere acceso al VPC endpoint o conexión al VPC):

```bash
BASE="https://vpce-<VPCE_ID>.execute-api.us-east-1.vpce.amazonaws.com/production"
HOST="Host: <API_GW_ID>.execute-api.us-east-1.amazonaws.com"
KEY="x-api-key: <API_KEY_PROD>"

# Health checks
curl -s "$BASE/health" -H "$HOST" -H "$KEY"
curl -s "$BASE/health/ready" -H "$HOST" -H "$KEY"

# Endpoints de negocio
curl -s "$BASE/api/websol/ejecutivos-cartera" -H "$HOST" -H "$KEY"
curl -s "$BASE/api/reportes/loteria/acumulacion?idDetalle=1174" -H "$HOST" -H "$KEY"
curl -s "$BASE/api/reportes/sorteo/acumulacion?idDetalle=1174" -H "$HOST" -H "$KEY"
curl -s "$BASE/api/reportes/sorteo/resultado" -H "$HOST" -H "$KEY"
curl -s "$BASE/api/reportes/loteria/resultado" -H "$HOST" -H "$KEY"

# Verificar que sin API key devuelva 403
curl -s -o /dev/null -w "%{http_code}" "$BASE/health" -H "$HOST"
# Esperado: 403
```

**Resultados esperados 7/7:**

| Endpoint | HTTP esperado |
|---|---|
| `/health` | 200 — `{"status":"Healthy"}` |
| `/health/ready` | 200 — `{"status":"Ready","details":{"database":"Connected"}}` |
| `/api/websol/ejecutivos-cartera` | 200 — lista ejecutivos |
| `/api/reportes/loteria/acumulacion` | 200 — data o lista vacía |
| `/api/reportes/sorteo/acumulacion` | 200 — data o lista vacía |
| `/api/reportes/sorteo/resultado` | 200 — ganadores |
| `/api/reportes/loteria/resultado` | 200 — ganadores |
| Sin `x-api-key` | 403 |

‼️ **IMPORTANTE:** Si endpoints de negocio devuelven 500 con `EXECUTE permission denied` → los GRANTs SQL no están aplicados. Escalar a DBA Cafu. Ver [06-contingencia.md](06-contingencia.md).
