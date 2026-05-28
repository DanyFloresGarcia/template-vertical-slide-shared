# Plan: API Gateway para QA — Col Satelites Integracion

**Fecha:** 2026-04-28
**Responsable:** Jack Aguilar
**Branch:** feature/report-millioncity
**Ejecutor:** Claude (Sonnet, sesion dedicada)

---

## Objetivo

Crear HTTP API Gateway con VPC Link para exponer 7 endpoints HTTP de ECS Fargate a QA. ALB es interno (VPC privada), QA necesita URL publica.

---

## Decision tomada

**HTTP API (`apigatewayv2`)** — directo a ALB sin NLB intermedio. Razones:
- Mas simple (5 pasos vs 10+)
- Mas barato (~$1/M vs ~$3.50/M requests)
- Suficiente para QA (sin API Key nativo)
- Si produccion requiere API Key → migrar a REST API + NLB en ese momento

---

## Infra existente (verificada 2026-04-28)

| Recurso | Valor |
|---------|-------|
| ALB ARN | `arn:aws:elasticloadbalancing:us-west-2:426985588491:loadbalancer/app/alb-col-qa-sat-api-integracion/2ab95918ca3ac678` |
| ALB DNS | `internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com` |
| ALB Listener ARN | Obtener con `aws elbv2 describe-listeners --load-balancer-arn <ALB_ARN>` |
| Listener port | HTTP:80 → forward to TG 8080 |
| TG ARN | `arn:aws:elasticloadbalancing:us-west-2:426985588491:targetgroup/tg-col-qa-sat-integ-8080/76c3f15bd010b123` |
| TG Health | **healthy** (verificado) |
| VPC | `vpc-006dcc870e1c3881a` |
| Subnets (privadas) | `subnet-072a8fac7f6dffd1f`, `subnet-020e191130dbf8e92` |
| Security Group | `sg-0fb336c94b547cbec` |
| ECS Cluster | `ecs-col-satelite-cluster-api_integracion` |
| ECS Service | `svc-col-satelite-api-integracion` (running=1, steady state) |
| AWS Profile | `JackAcity` |
| AWS Region | `us-west-2` |
| AWS Account | `426985588491` |

---

## Scope

### IN
- VPC Link (`apigatewayv2`) → ALB interno
- HTTP API con rutas `ANY /{proxy+}` y `ANY /`
- Stage `production` (auto-deploy)
- Verificacion 7 endpoints desde fuera VPC
- Actualizar documentacion

### OUT
- Custom domain, WAF, throttling
- CORS en API Gateway (app .NET lo maneja)
- API Key (no soportado en HTTP API — QA no lo necesita)
- Cambios a ALB, ECS, TG, SG, IAM — NADA existente se toca

---

## Reglas de ejecucion

### Guardrails

1. **NO tocar recursos existentes** (ALB, ECS, TG, SG, IAM). Solo crear nuevos.
2. **Checkpoint humano** antes de cada operacion de creacion AWS. Mostrar comando exacto, esperar aprobacion.
3. **Dry-run mental** antes de cada comando: decir que espero que pase y que voy a verificar.
4. **NO eliminar nada** sin OK explicito del usuario.
5. **Si fallo 1 vez** → STOP, diagnosticar, mostrar hallazgo. NO iterar solo.
6. **UTF-8 sin BOM** para cualquier archivo JSON. Usar `[System.Text.UTF8Encoding]::new($false)`.
7. **PowerShell** para HTTP requests (no curl — IPv6 issue en Windows).
8. **Todos los comandos** con `--profile JackAcity --region us-west-2`.

### Salidas predefinidas (si falla)

| Fallo | Accion |
|-------|--------|
| Permission denied en `apigatewayv2:Create*` | STOP. Documentar permiso faltante. Solicitar admin. |
| VPC Link queda PENDING >5 min | STOP. Verificar subnet ENI capacity. Rollback si >10 min. |
| SG bloquea trafico VPC Link → ALB | STOP. Documentar regla inbound necesaria. Pedir OK para agregar. |
| Timeout en endpoints via API Gateway | Diagnosticar: VPC Link status, integracion URI, ALB listener. No reintentar sin entender causa. |
| Cualquier error 2 veces consecutivas | STOP. Rollback completo. Replantear approach. |

---

## Pasos

### Pre-flight (verificar antes de arrancar)

```powershell
# 1. ECS healthy
aws ecs describe-services --cluster ecs-col-satelite-cluster-api_integracion --services svc-col-satelite-api-integracion --query "services[0].{status:status,running:runningCount}" --profile JackAcity --region us-west-2 --output json

# 2. TG healthy
aws elbv2 describe-target-health --target-group-arn "arn:aws:elasticloadbalancing:us-west-2:426985588491:targetgroup/tg-col-qa-sat-integ-8080/76c3f15bd010b123" --profile JackAcity --region us-west-2 --query "TargetHealthDescriptions[0].TargetHealth.State" --output text

# 3. No existe API Gateway previo
aws apigatewayv2 get-apis --profile JackAcity --region us-west-2 --query "Items[?Name=='api-gateway-col-satelite-api-integracion'].ApiId" --output text

# 4. Obtener Listener ARN (se necesita para integracion)
aws elbv2 describe-listeners --load-balancer-arn "arn:aws:elasticloadbalancing:us-west-2:426985588491:loadbalancer/app/alb-col-qa-sat-api-integracion/2ab95918ca3ac678" --profile JackAcity --region us-west-2 --query "Listeners[0].ListenerArn" --output text
```

Criterio: ECS running=1, TG healthy, no API Gateway previo, listener ARN obtenido.

### Paso 1: Crear VPC Link

```powershell
aws apigatewayv2 create-vpc-link --name vpclink-col-sat-api-integracion --subnet-ids subnet-072a8fac7f6dffd1f subnet-020e191130dbf8e92 --security-group-ids sg-0fb336c94b547cbec --profile JackAcity --region us-west-2
```

Espero: VPC Link ID retornado. Status → AVAILABLE (2-3 min).

Verificar:
```powershell
aws apigatewayv2 get-vpc-link --vpc-link-id <ID> --profile JackAcity --region us-west-2 --query "VpcLinkStatus" --output text
```

### Paso 2: Crear HTTP API

```powershell
aws apigatewayv2 create-api --name api-gateway-col-satelite-api-integracion --protocol-type HTTP --profile JackAcity --region us-west-2
```

Espero: API ID retornado.

### Paso 3: Crear integracion VPC Link → ALB

```powershell
aws apigatewayv2 create-integration --api-id <API_ID> --integration-type HTTP_PROXY --integration-method ANY --integration-uri <LISTENER_ARN> --connection-type VPC_LINK --connection-id <VPC_LINK_ID> --payload-format-version 1.0 --profile JackAcity --region us-west-2
```

Espero: Integration ID retornado.

### Paso 4: Crear rutas

```powershell
# Catch-all para /api/*, /health/ready, etc.
aws apigatewayv2 create-route --api-id <API_ID> --route-key "ANY /{proxy+}" --target "integrations/<INTEGRATION_ID>" --profile JackAcity --region us-west-2

# Raiz / (para GET /health sin trailing path)
aws apigatewayv2 create-route --api-id <API_ID> --route-key "ANY /" --target "integrations/<INTEGRATION_ID>" --profile JackAcity --region us-west-2
```

Espero: 2 Route IDs retornados.

### Paso 5: Crear stage + deploy

```powershell
aws apigatewayv2 create-stage --api-id <API_ID> --stage-name production --auto-deploy --profile JackAcity --region us-west-2
```

URL resultado: `https://<API_ID>.execute-api.us-west-2.amazonaws.com/production`

### Paso 6: Verificar 7 endpoints

```powershell
$BASE = "https://<API_ID>.execute-api.us-west-2.amazonaws.com/production"
Invoke-RestMethod "$BASE/health"
Invoke-RestMethod "$BASE/health/ready"
Invoke-RestMethod "$BASE/api/websol/ejecutivos-cartera"
Invoke-RestMethod "$BASE/api/reportes/loteria/acumulacion?idDetalle=1153"
Invoke-RestMethod "$BASE/api/reportes/sorteo/acumulacion?idDetalle=1"
Invoke-RestMethod "$BASE/api/reportes/sorteo/resultado"
Invoke-RestMethod "$BASE/api/reportes/loteria/resultado"
```

Criterio: 7/7 HTTP 200 con data consistente.

---

## Rollback (si algo sale mal)

Eliminar en orden inverso. Cada comando es seguro (falla silenciosamente si no existe):

```powershell
aws apigatewayv2 delete-stage --api-id <API_ID> --stage-name production --profile JackAcity --region us-west-2
# listar y eliminar rutas
aws apigatewayv2 delete-integration --api-id <API_ID> --integration-id <INTEGRATION_ID> --profile JackAcity --region us-west-2
aws apigatewayv2 delete-api --api-id <API_ID> --profile JackAcity --region us-west-2
aws apigatewayv2 delete-vpc-link --vpc-link-id <VPC_LINK_ID> --profile JackAcity --region us-west-2
```

Impacto rollback: ZERO. No toca ningun recurso existente.

---

## Post-exito

1. Actualizar `estado-deploy-aws.md` con API Gateway ID y URL
2. Actualizar `plantilla-despliegue-aws.md` seccion 4 con valores reales
3. Compartir URL a QA: `https://<API_ID>.execute-api.us-west-2.amazonaws.com/production`
4. Commit + push branch

---

## Documentacion de referencia

- `docs/specs/deploy/plantilla-despliegue-aws.md` — plantilla con nombres reales (actualizada hoy)
- `docs/specs/deploy/estado-deploy-aws.md` — estado actual ECS/ALB/TG
- `docs/specs/deploy/guia-docker-local.md` — guia Docker local
- `docs/sessions/2026-04-28-ecs-deploy.md` — session log con errores y lecciones
