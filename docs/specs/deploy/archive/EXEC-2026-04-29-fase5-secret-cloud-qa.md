# Plan Fase 5: Migrar Secret + Task ECS a Servidor QA Cloud

**Fecha:** 2026-04-29
**Responsable:** Jack Aguilar
**Branch:** feature/report-millioncity
**Ejecutor:** Claude (Sonnet)
**Lineamiento LT (Dany):** *"No necesitas crear nueva imagen, solo cambias en el secret y vuelves a crear el task."*

---

## Objetivo

Mover deploy QA del servidor on-prem `DemeterQA` al servidor cloud QA en AWS:

| Aspecto | Antes (Fase 4) | Despues (Fase 5) |
|---------|----------------|------------------|
| Servidor | `10.99.202.4\DEMETER_QA,1482` | `172.32.2.152\RESET,1482` |
| Alias docs | DemeterQA / SRVQADB03 | "QA AWS" / "AWS RESET" / "AWS PROMOCIONES" |
| Usuario | `usr_app` | `app_api_prmoc_satelites` |
| Imagen Docker | latest (no cambia) | latest (NO cambia) |
| Task Def revision | 4 | 5 |
| Secret AWS | secret-col-satelite-api-integracion (mismo ARN) | mismo ARN, valor actualizado |

---

## Insumos verificados (servidor QA cloud)

| Campo | Valor |
|-------|-------|
| Host | `172.32.2.152\RESET,1482` |
| DBs | `bd_promocion_ejecucion`, `bd_promocion_resultado` |
| Schema | `sch_colsat` (mismo) |
| Usuario | `app_api_prmoc_satelites` |
| Password | `PUisUf39m]?)2uX6` |
| Tipo cuenta | Lectura (SELECT + EXECUTE) |
| Permisos | 9 SPs sch_colsat + 12+ tablas SELECT |
| Fuente | `docs/requests/cartera/Consolidado de Permisos - Contigencia Satelites.xlsx` hoja `Resumen` y `Permisos` |

---

## Insumos verificados (infra AWS)

| Recurso | Valor |
|---------|-------|
| Secret Manager ARN | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` |
| Task Definition family | `task-col-satelite-api_integracion` (revision 4 → 5) |
| ECS Cluster | `ecs-col-satelite-cluster-api_integracion` |
| ECS Service | `svc-col-satelite-api-integracion` |
| Imagen | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest` |

---

## Guardrails

1. CHECKPOINT humano antes de cada paso destructivo.
2. NO crear imagen Docker nueva.
3. NO eliminar revision 4 (rollback).
4. UTF-8 sin BOM en archivos JSON (`[System.Text.UTF8Encoding]::new($false)` en PowerShell).
5. `--profile JackAcity --region us-west-2` siempre.
6. Si smoke test falla post-deploy → rollback a revision 4 inmediato.
7. Valores connection string deben tener `TrustServerCertificate=true` (mismo patron actual).

---

## Pre-flight

```bash
# 1. Service ACTIVE running=1
aws ecs describe-services --cluster ecs-col-satelite-cluster-api_integracion \
  --services svc-col-satelite-api-integracion \
  --query "services[0].{status:status,running:runningCount,taskDef:taskDefinition}" \
  --profile JackAcity --region us-west-2

# 2. Imagen latest disponible en ECR
aws ecr describe-images \
  --repository-name ecr-col-satelite-api-integracion \
  --image-ids imageTag=latest \
  --query "imageDetails[0].imagePushedAt" \
  --profile JackAcity --region us-west-2

# 3. Verificar conectividad ECS Fargate al nuevo host (security group permite 1482)
aws ec2 describe-security-groups --group-ids sg-0fb336c94b547cbec \
  --query "SecurityGroups[0].IpPermissionsEgress" \
  --profile JackAcity --region us-west-2

# 4. Leer secreto actual (no exponer valor en logs)
aws secretsmanager describe-secret \
  --secret-id "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" \
  --profile JackAcity --region us-west-2
```

Criterio: service running=1 con task def rev 4, imagen latest existe, SG egress permite 1482 al subnet del nuevo host.

> **Nota red:** servidor `172.32.2.152` esta en VPC ECS (`172.32.0.0/16`). Verificar que SG `sg-0fb336c94b547cbec` permita egress al puerto 1482 en ese rango. Si no → ajustar SG (ticket plataforma) o usar SG del servidor RDS.

---

## Fase 1: Actualizar secret

### Paso 1: Construir nuevo JSON secret

Crear archivo temporal sin BOM:

```powershell
$json = @'
{
    "CONNECTION_PROMOTION_DB": "Server=172.32.2.152\\RESET,1482;Database=bd_promocion_ejecucion;User Id=app_api_prmoc_satelites;Password=PUisUf39m]?)2uX6;TrustServerCertificate=true",
    "CONNECTION_PROMOTION_RESULTADO_DB": "Server=172.32.2.152\\RESET,1482;Database=bd_promocion_resultado;User Id=app_api_prmoc_satelites;Password=PUisUf39m]?)2uX6;TrustServerCertificate=true"
}
'@

[System.IO.File]::WriteAllText("$PWD\new-secret.json", $json, [System.Text.UTF8Encoding]::new($false))
```

> **OJO:** PowerShell escapa `\` como `\\` en here-string. AWS CLI lee el JSON tal cual.
> **OJO password:** caracteres especiales `]?)` requieren escape o pasar via file (mejor file).

### Paso 2: put-secret-value (con file)

```bash
MSYS_NO_PATHCONV=1 aws secretsmanager put-secret-value \
  --secret-id "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" \
  --secret-string "file://new-secret.json" \
  --profile JackAcity --region us-west-2 \
  --query "VersionId" --output text
```

### Paso 3: Verificar nuevo valor (parseable)

```bash
aws secretsmanager get-secret-value \
  --secret-id "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" \
  --query "SecretString" --output text \
  --profile JackAcity --region us-west-2 | python -m json.tool
```

Espero: JSON valido con host `172.32.2.152\RESET,1482`.

### Paso 4: Eliminar archivo temporal

```bash
rm new-secret.json
```

---

## Fase 2: Re-crear task definition

### Paso 5: Obtener task def actual

```bash
aws ecs describe-task-definition \
  --task-definition task-col-satelite-api_integracion:4 \
  --query "taskDefinition" \
  --profile JackAcity --region us-west-2 > taskdef-current.json
```

### Paso 6: Limpiar JSON para re-register

Eliminar campos read-only via Python o script PowerShell:

```powershell
$td = Get-Content taskdef-current.json -Raw | ConvertFrom-Json
$td.PSObject.Properties.Remove('taskDefinitionArn')
$td.PSObject.Properties.Remove('revision')
$td.PSObject.Properties.Remove('status')
$td.PSObject.Properties.Remove('requiresAttributes')
$td.PSObject.Properties.Remove('compatibilities')
$td.PSObject.Properties.Remove('registeredAt')
$td.PSObject.Properties.Remove('registeredBy')

# Guardar sin BOM
$json = $td | ConvertTo-Json -Depth 20
[System.IO.File]::WriteAllText("$PWD\taskdef-new.json", $json, [System.Text.UTF8Encoding]::new($false))
```

### Paso 7: Register nueva revision (rev 5)

```bash
MSYS_NO_PATHCONV=1 aws ecs register-task-definition \
  --cli-input-json file://taskdef-new.json \
  --query "taskDefinition.{family:family,rev:revision,arn:taskDefinitionArn}" \
  --profile JackAcity --region us-west-2
```

Espero: `revision=5`, mismo `family`.

### Paso 8: Cleanup files

```bash
rm taskdef-current.json taskdef-new.json
```

---

## Fase 3: Force deployment

### Paso 9: Update service a rev 5

```bash
aws ecs update-service \
  --cluster ecs-col-satelite-cluster-api_integracion \
  --service svc-col-satelite-api-integracion \
  --task-definition task-col-satelite-api_integracion:5 \
  --force-new-deployment \
  --profile JackAcity --region us-west-2 \
  --query "service.deployments[0].{rollout:rolloutState,desired:desiredCount,running:runningCount}"
```

### Paso 10: Esperar steady state

```bash
aws ecs wait services-stable \
  --cluster ecs-col-satelite-cluster-api_integracion \
  --services svc-col-satelite-api-integracion \
  --profile JackAcity --region us-west-2

# Confirmar
aws ecs describe-services --cluster ecs-col-satelite-cluster-api_integracion \
  --services svc-col-satelite-api-integracion \
  --query "services[0].{status:status,running:runningCount,taskDef:taskDefinition,events:events[0:3]}" \
  --profile JackAcity --region us-west-2
```

Criterio: status=ACTIVE, running=1, taskDef apunta a rev 5, sin events de fallo.

### Paso 11: Verificar logs sin errores conexion

```bash
aws logs tail /ecs/task-col-satelite-api_integracion \
  --since 5m --profile JackAcity --region us-west-2 | head -50
```

Buscar:
- ✓ `Now listening on: http://[::]:8080`
- ✓ `Application started`
- ✗ `SqlException`, `Login failed`, `Connection timed out`

---

## Fase 4: Smoke test 7/7 contra QA AWS cloud

### Paso 12: Postman desde Chrome (ModHeader) o Postman app

Mismo conjunto que Fase REST API:

```
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production/health
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production/health/ready
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production/api/websol/ejecutivos-cartera
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production/api/reportes/loteria/acumulacion?idDetalle=1153
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production/api/reportes/sorteo/acumulacion?idDetalle=1
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production/api/reportes/sorteo/resultado
https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production/api/reportes/loteria/resultado
```

Header: `x-api-key: zE5bzul1Du70hty7ZlJVX15Sa3EJBBGh8YPco7Im`

Criterio: 7/7 HTTP 200. Datos pueden diferir vs DemeterQA (otro servidor, otra data).

> **Importante:** validar que `/health/ready` devuelve `DB Connected` (no `Disconnected`).

---

## Rollback

Si smoke falla o logs muestran errores conexion:

```bash
# 1. Volver a rev 4 (DemeterQA)
aws ecs update-service \
  --cluster ecs-col-satelite-cluster-api_integracion \
  --service svc-col-satelite-api-integracion \
  --task-definition task-col-satelite-api_integracion:4 \
  --force-new-deployment \
  --profile JackAcity --region us-west-2

# 2. Esperar stable
aws ecs wait services-stable \
  --cluster ecs-col-satelite-cluster-api_integracion \
  --services svc-col-satelite-api-integracion \
  --profile JackAcity --region us-west-2

# 3. (Opcional) Restaurar secret a DemeterQA si el problema fue secret
aws secretsmanager put-secret-value \
  --secret-id "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" \
  --secret-string "file://secret-demeter-backup.json" \
  --profile JackAcity --region us-west-2
```

> **Backup recomendado:** antes de Paso 2, guardar valor actual:
> ```bash
> aws secretsmanager get-secret-value --secret-id <ARN> --query "SecretString" --output text > secret-demeter-backup.json
> ```

---

## Post-exito

1. Actualizar `estado-deploy-aws.md`:
   - Servidor QA: `172.32.2.152\RESET,1482`
   - Task Def revision 5
   - Secret valor actualizado (sin exponer creds)
2. Actualizar `plantilla-despliegue-aws.md` Seccion 1 (Secrets) con nuevo Server.
3. Actualizar `docs/specs/deploy/README.md` tabla "Ambientes" — QA pasa a cloud, on-prem deprecated.
4. Eliminar `secret-demeter-backup.json` post 24h sin issues.
5. Commit: `docs+infra: fase 5 — secret + task ECS rev 5 apuntando a QA AWS cloud`

---

## Riesgos y mitigaciones

| Riesgo | Probabilidad | Mitigacion |
|--------|-------------|-----------|
| SG ECS no permite egress a 172.32.2.152:1482 | Media | Pre-flight check 3; solicitar regla SG si bloquea |
| Caracteres especiales password rompen JSON | Media | Pasar via file (Paso 2), no inline |
| Task no levanta (CrashLoopBackOff) | Baja | Rollback automatico a rev 4 |
| `app_api_prmoc_satelites` no tiene EXECUTE en algun SP | Media | Pre-validar con DBA antes (`docs/requests/cartera/Consolidado...xlsx`) |
| Datos en QA AWS difieren significativamente de DemeterQA | Alta | Esperado — no es bug, ajustar expectativas en smoke |
| `\` en host name (`RESET\172...`) escape issues | Media | JSON requiere `\\`; verificar parseo Python en Paso 3 |

---

## Checklist sesion Sonnet

- [ ] Pre-flight 4 checks
- [ ] Backup secret actual
- [ ] Paso 1-4: actualizar secret
- [ ] Paso 5-8: re-crear task def (rev 5)
- [ ] Paso 9-11: deploy + esperar steady + verificar logs
- [ ] Paso 12: smoke 7/7
- [ ] Si OK: actualizar docs + commit
- [ ] Si FAIL: rollback a rev 4 + diagnostico

---

## Referencias

- Endpoint cloud QA: `docs/requests/cartera/Consolidado de Permisos - Contigencia Satelites.xlsx` hoja Resumen
- Task Def actual: rev 4 (en `estado-deploy-aws.md`)
- Plantilla deploy: `docs/specs/deploy/plantilla-despliegue-aws.md`
- Lineamientos Dany: `docs/specs/ExamplePlantillaDespliegue.md`
- Memory: `project_qa_aws_db_endpoint.md`
