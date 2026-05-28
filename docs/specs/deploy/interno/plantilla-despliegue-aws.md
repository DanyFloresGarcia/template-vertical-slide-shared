# Plantilla de Despliegue AWS — Col Satélites Integración

> ‼️ **DEPRECATED para PROD.** Para Producción usar `docs/specs/deploy/runbook-plataforma-v3.md` (naming ADR-006). Este template solo aplica como snapshot histórico de los recursos QA ya creados (us-west-2, naming ADR-001 legacy).
>
> **Actualizado:** 2026-04-29 — Fase 5 aplicada: secret apunta a QA AWS Cloud, task def rev 5.

## 1. Secrets Manager

| Configuración | Valor |
|---------------|-------|
| Nombre | `secret-col-satelite-api-integracion` |
| ARN | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` |
| Tipo | Otro tipo de Secreto → Texto no cifrado |
| Valor actual | QA AWS Cloud `172.32.2.152\RESET,1482`, user `app_api_prmoc_satelites` |

**Valor actual (Fase 5, 2026-04-29):**

```json
{
    "CONNECTION_PROMOTION_DB": "Server=172.32.2.152\\RESET,1482;Database=bd_promocion_ejecucion;User Id=app_api_prmoc_satelites;Password=<pwd>;TrustServerCertificate=true",
    "CONNECTION_PROMOTION_RESULTADO_DB": "Server=172.32.2.152\\RESET,1482;Database=bd_promocion_resultado;User Id=app_api_prmoc_satelites;Password=<pwd>;TrustServerCertificate=true"
}
```

**Plantilla genérica:**

```json
{
    "CONNECTION_PROMOTION_DB": "Data Source=<host>;Initial Catalog=<db>;User ID=<user>;Password=<password>;",
    "CONNECTION_PROMOTION_RESULTADO_DB": "Data Source=<host>;Initial Catalog=<db>;User ID=<user>;Password=<password>;"
}
```

> **Importante:** NO pegar JSON desde AWS Console (introduce BOM/0x0D). Usar CLI:
> ```powershell
> aws secretsmanager put-secret-value --secret-id <ARN> --secret-string '<json>' --region us-west-2 --profile JackAcity
> ```

---

## 2. Amazon ECR

| Configuración | Valor |
|---------------|-------|
| Nombre repositorio | `ecr-col-satelite-api-integracion` |
| Etiquetas de imagen | Mutable |
| Cifrado | AES-256 |
| URI | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion` |

### Comandos Push

```bash
# Login
aws ecr get-login-password --region us-west-2 --profile JackAcity | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com

# Tag
docker tag col-satelites-integration:1.0 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest

# Push
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
```

---

## 3. Amazon ECS

### Task Definition

| Configuración | Nombre real en AWS |
|---------------|-------------------|
| Family | `task-col-satelite-api_integracion` |
| Revision activa | **5** (Fase 5, 2026-04-29) — rev 4 conservada para rollback |
| Infraestructura | AWS Fargate |
| Nombre contenedor | `contenedor-col-satelite-api_integracion` |
| URI de imagen | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest` |
| Puerto | 8080 / TCP / HTTP |
| Runtime Platform | X86_64 / LINUX |
| CPU / Memory | 1024 / 3072 |
| IAM Role | `role-col-qa-ecs-satelites_api_integracion` (execution + task) |

Variables de entorno del contenedor:

| Variable | Valor |
|----------|-------|
| `ASPNETCORE_URLS` | `http://+:8080` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `AWS_REGION` | `us-west-2` |
| `WebSol__Database__PromotionSecretName` | ARN del secreto (paso 1) |
| `WebSol__Database__PromotionResultadoSecretName` | ARN del secreto (paso 1) |

> **CRITICO:** Puerto DEBE ser >=1024. Container usa non-root user (`appuser`).
> Puerto 80 causa `SocketException(13): Permission denied` → exit 139.

> **JSON para CLI:** Usar `[System.Text.UTF8Encoding]::new($false)` al escribir archivos JSON.
> PowerShell `Out-File -Encoding utf8` agrega BOM que rompe `aws ecs register-task-definition --cli-input-json`.

### Cluster

| Configuración | Nombre real en AWS |
|---------------|-------------------|
| Nombre | `ecs-col-satelite-cluster-api_integracion` |
| Infraestructura | Solo Fargate |

### Servicio

| Configuración | Nombre real en AWS |
|---------------|-------------------|
| Nombre | `svc-col-satelite-api-integracion` |
| Task Definition | `task-col-satelite-api_integracion:4` |
| Proveedor de capacidad | FARGATE |
| Versión plataforma | LATEST |
| Estrategia | Réplica (desired=1) |

> **Nota:** `loadBalancers.containerPort` es inmutable despues de crear servicio.
> Si hay que cambiar puerto, eliminar servicio y recrear. Guardar network config antes.

### Redes

| Configuración | Valor real en AWS |
|---------------|-------------------|
| VPC | `vpc-006dcc870e1c3881a` |
| Subnets (privadas) | `subnet-072a8fac7f6dffd1f`, `subnet-020e191130dbf8e92` |
| Security Group | `sg-0fb336c94b547cbec` |
| IP pública | DISABLED |

### Balanceador de Carga (ALB)

| Configuración | Valor real en AWS |
|---------------|-------------------|
| Nombre | `alb-col-qa-sat-api-integracion` |
| ARN | `arn:aws:elasticloadbalancing:us-west-2:426985588491:loadbalancer/app/alb-col-qa-sat-api-integracion/2ab95918ca3ac678` |
| DNS | `internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com` |
| Tipo | Application Load Balancer (interno) |
| Listener | HTTP:80 → forward to TG |

### Target Group

| Configuración | Valor real en AWS |
|---------------|-------------------|
| Nombre | `tg-col-qa-sat-integ-8080` |
| ARN | `arn:aws:elasticloadbalancing:us-west-2:426985588491:targetgroup/tg-col-qa-sat-integ-8080/76c3f15bd010b123` |
| Puerto | 8080 |
| Health check | `/health` HTTP 200 |
| Target type | ip |

> **Nota:** Puerto de Target Group es inmutable. Si hay que cambiar, crear TG nuevo y actualizar ALB listener.

### CloudWatch Logs

| Configuración | Valor |
|---------------|-------|
| Log group | `/ecs/task-col-satelite-api_integracion` |
| Stream pattern | `ecs/contenedor-col-satelite-api_integracion/{task-id}` |

---

## 4. API Gateway — REST API v1 OPERATIVO (2026-04-28)

### Configuracion real

| Configuración | Valor real en AWS |
|---------------|------------------|
| Nombre | `api-gateway-col-satelite-api-integracion` |
| REST API ID | `2ngfmp3sye` |
| Tipo | REST API Regional (`apigateway` v1) |
| Stage | `production` |
| Deployment ID | `xa7gem` |
| URL base | `https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production` |
| Recursos | `ANY /` + `ANY /{proxy+}` + `OPTIONS /{proxy+}` (CORS) |
| API Key nombre | `key-col-satelite-api-integracion` |
| API Key ID | `vr6c0y6am5` |
| API Key value | `zE5bzul1Du70hty7ZlJVX15Sa3EJBBGh8YPco7Im` |
| Usage Plan nombre | `usage-plan-col-satelite-api-integracion` |
| Usage Plan ID | `tgl0be` |
| Timeout | 29000 ms |
| CORS | `Access-Control-Allow-Headers: *`, Methods: `ANY,OPTIONS`, Origin: `*` |

### Integracion (Path A — VPC Link v2 + ALB)

| Campo | Valor |
|-------|-------|
| `connectionType` | `VPC_LINK` |
| `connectionId` | `mzm6pg` (VPC Link v2 existente, AVAILABLE) |
| `integrationTarget` | `arn:aws:elasticloadbalancing:us-west-2:426985588491:loadbalancer/app/alb-col-qa-sat-api-integracion/2ab95918ca3ac678` |
| URI root | `http://internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com/` |
| URI proxy | `http://internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com/{proxy}` |

> **Nota Path A:** Se usa VPC Link v2 (`mzm6pg`) en lugar de VPC Link v1 con NLB.
> Campo `integrationTarget` (ARN del ALB) requerido para VpcLinkV2 en REST API.
> Requiere AWS CLI >= 2.34.38 o boto3 >= 1.42.97.
> Ver `analisis-vpclink-v2-rest-api.md` para detalle de validacion tecnica.

### Endpoints verificados QA

| # | Endpoint | Resultado |
|---|----------|-----------|
| 1 | `GET /health` | 200 Healthy ✓ |
| 2 | `GET /health/ready` | 200 DB Connected ✓ |
| 3 | `GET /api/websol/ejecutivos-cartera` | 200 ✓ |
| 4 | `GET /api/reportes/loteria/acumulacion?idDetalle=1153` | 200 ✓ |
| 5 | `GET /api/reportes/sorteo/acumulacion?idDetalle=1` | 200 ✓ |
| 6 | `GET /api/reportes/sorteo/resultado` | 200 ✓ |
| 7 | `GET /api/reportes/loteria/resultado` | 200 ✓ |
| — | Sin header `x-api-key` | 403 Forbidden ✓ |

**Coleccion Postman:** `docs/specs/deploy/postman-col-satelites-qa-rest-api.json`

### Cumplimiento guia Dany — 2 desviaciones documentadas

Comparado contra `docs/specs/ExamplePlantillaDespliegue.md` (api-comunicaciones).

#### 1. CORS Allow-Origin = `*` (QA temporal)

| Aspecto | Guia Dany | Implementacion actual |
|---------|----------|----------------------|
| Allow-Headers | `*` | `*` ✓ |
| Allow-Methods | (no especifica) | `ANY,OPTIONS` |
| Allow-Origin | `https://acity-notificacions.netlify.app`, `https://www.casinoatlanticcity.com` | `*` |

**Razón:** entorno QA, consumido solo por equipo QA interno. Sin frontend publico todavia.
**Decision (Jack, 2026-04-29):** mantener `*` para QA. Restringir a URLs especificas cuando se promueva a produccion / se exponga a frontend casino.
**Pendiente produccion:** cambiar `Access-Control-Allow-Origin` de `*` a `https://acity-notificacions.netlify.app, https://www.casinoatlanticcity.com` (o URLs reales del frontend casino).

#### 2. Politica TLS_2_0 — N/A sin custom domain

| Aspecto | Guia Dany | Implementacion actual |
|---------|----------|----------------------|
| Politica seguridad | `TLS_2_0` | N/A |

**Razón:** la politica de seguridad TLS en API Gateway solo es configurable a nivel de **custom domain name**. El REST API expuesto via `https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production` (default execute-api endpoint) ya soporta TLS 1.2+ por default a nivel de AWS, sin opcion de configurar.
**Pendiente produccion:** si se crea custom domain (ej: `api-col-satelite.acity.com.pe`) → setear `securityPolicy=TLS_1_2`.
**Referencia:** otros custom domains en cuenta usan `TLS_1_2` (= `TLS_2_0` en consola UI):
- `api-altenar.acity.com.pe`
- `api-dev-ivr.acity.com.pe`
- `stg-api-filtro-avanzado-juegos.acity.com.pe`
- `stg-api-jackpot.acity.com.pe`
- `stg-api-poker.casinoatlanticcity.com`

---

## 5. Resumen de Nombres (real vs plantilla original)

| Recurso | Nombre real en AWS | Plantilla original (deprecada) |
|---------|-------------------|-------------------------------|
| Secret | `secret-col-satelite-api-integracion` | (igual) |
| ECR Repo | `ecr-col-satelite-api-integracion` | (igual) |
| Task Definition | `task-col-satelite-api_integracion` | `ecstaskdef-col-satelite-api-integracion` |
| Container | `contenedor-col-satelite-api_integracion` | `col-satelites-api` |
| Cluster | `ecs-col-satelite-cluster-api_integracion` | `ecscluster-col-satelite-api-integracion` |
| Servicio ECS | `svc-col-satelite-api-integracion` | `ecs-col-satelite-api-integracion` |
| ALB | `alb-col-qa-sat-api-integracion` | (no documentado) |
| Target Group | `tg-col-qa-sat-integ-8080` | (no documentado) |
| VPC | `vpc-006dcc870e1c3881a` | (no documentado) |
| Security Group | `sg-0fb336c94b547cbec` | (no documentado) |
| API Gateway | `api-gateway-col-satelite-api-integracion` (`2ngfmp3sye`) | `api-gateway-col-satelite-api-integracion` |
| API Key | `key-col-satelite-api-integracion` (`vr6c0y6am5`) | `key-col-satelite-api-integracion` |
| Usage Plan | `usage-plan-col-satelite-api-integracion` (`tgl0be`) | `usage-plan-col-satelite-api-integracion` |

---

## 6. Lecciones de deploy (2026-04-28)

| Error | Causa | Regla |
|-------|-------|-------|
| Puerto 80 + non-root | `appuser` no puede bind <1024 | Siempre 8080+ en Fargate con non-root |
| BOM en JSON | PowerShell `Out-File -Encoding utf8` | Usar `UTF8Encoding($false)` para AWS CLI |
| TG port inmutable | AWS constraint | Verificar constraints antes de crear. Si error → recrear recurso |
| Service loadBalancers inmutable | AWS constraint | Planificar puerto correcto ANTES de crear servicio |
| Nombres reales ≠ plantilla | Alguien creó en consola con otros nombres | Siempre verificar `aws describe-*` antes de asumir |
