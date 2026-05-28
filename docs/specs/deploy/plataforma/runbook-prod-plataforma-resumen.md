---
title: "Runbook Plataforma — Resumen Ejecución Rápida"
subtitle: "Col Satélites Integración · Producción us-east-1"
author: "Jack Aguilar"
date: "2026-05-08"
---

<div class="title-page">
<p class="tp-casino">ATLANTIC CITY CASINO</p>
<p class="tp-service">Col Satélites Integración</p>
<p class="tp-doc">Runbook Plataforma<br>Resumen Ejecución Rápida</p>
<p class="tp-meta">Producción us-east-1 &nbsp;·&nbsp; 2026-05-07</p>
<p class="tp-author">Jack Aguilar &nbsp;·&nbsp; jaaguilar@acity.com.pe</p>
<p class="tp-confidential">Confidencial — Uso interno</p>
</div>

# **Secrets Manager**

1. Ir a **Almacenar un secreto nuevo**
1. Seleccionar **Otro tipo de Secreto**
1. En **Texto no cifrado** ingresar el siguiente JSON (password te lo da Cafu DBA):

```json
{
  "CONNECTION_PROMOTION_DB": "Server=172.31.103.188\\RESET,1492;Database=bd_promocion_ejecucion;User Id=app_api_prmoc_satelites;Password=PASSWORD;TrustServerCertificate=true",
  "CONNECTION_PROMOTION_RESULTADO_DB": "Server=172.31.103.188\\RESET,1492;Database=bd_promocion_resultado;User Id=app_api_prmoc_satelites;Password=PASSWORD;TrustServerCertificate=true"
}
```

4. Como Secret name: **secret-col-satelite-api_integracion_prod**

‼️  **IMPORTANTE:** El password del usuario te lo compartirá Cafu DBA.

‼️  **IMPORTANTE — Backslash:** En el editor Plaintext de la consola, el servidor debe verse como `172.31.103.188\RESET,1492` (un solo backslash). Si ves `\\RESET` (dos backslashes visibles), borra uno — de lo contrario la conexión falla.

----------------------------------------------------------------------------------------------------------------------------------------------

# **IAM — Task Role (obligatorio antes de smoke test)**

El Task Role del ECS Service **debe** tener este permiso o todos los endpoints de negocio devuelven 500:

IAM Console → Roles → `role-col-prod-ecs-satelites_api_integracion` → Add permissions → Create inline policy → JSON:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": "secretsmanager:GetSecretValue",
      "Resource": "arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-*"
    }
  ]
}
```

Tras aplicar: ejecutar `force-new-deployment` del ECS Service.

**Síntoma si falta:** `/health` → 200, `/health/ready` → 200, endpoints de negocio → 500.

----------------------------------------------------------------------------------------------------------------------------------------------

# **Amazon ECR**

‼️  **IMPORTANTE:** El repositorio ya fue creado por Plataforma/Dany. Jack ya subió la imagen `1.0.3` (hotfix 2026-05-07). Verificar:

| **Campo** | **Valor** |
|--|--|
| Repository name | `ecr-col-satelite-api_integracion` |
| Region | `us-east-1` |
| Image tag mutability | IMMUTABLE |
| Imagen disponible | `1.0.3` (activa PROD 2026-05-07) |

----------------------------------------------------------------------------------------------------------------------------------------------

# **Amazon ECS — Cluster**

1. Ir a **ECS → Clusters → Create cluster**
2. Ingresar los siguientes valores:

| **Campo** | **Valor** |
|--|--|
| Cluster name | `ecscluster-col-satelite-api_integracion` |
| Infrastructure | AWS Fargate (serverless) |
| Tags | `Environment=production`, `Project=col-satelites-integracion` |

3. Click **Create**

----------------------------------------------------------------------------------------------------------------------------------------------

# **Amazon ECS — Task Definition**

1. Ir a **ECS → Task Definitions → Create new task definition**
2. Configuración general:

| **Campo** | **Valor** |
|--|--|
| Task definition family | `ecstskdef-col-satelite-api_integracion` |
| Launch type | AWS Fargate |
| OS / Architecture | Linux/X86_64 |
| CPU | 1024 (1 vCPU) |
| Memory | 3072 MB |
| Task role | `<TASK_ROLE_ARN>` |
| Task execution role | `<EXECUTION_ROLE_ARN>` |

3. Container definition:

| **Campo** | **Valor** |
|--|--|
| Container name | `contenedor-col-satelite-api_integracion` |
| Image URI | `426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0` |
| Container port | **8080** |
| Protocol | TCP |

4. Variables de entorno:

| **Key** | **Value** |
|--|--|
| `ASPNETCORE_URLS` | `http://+:8080` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `AWS_REGION` | `us-east-1` |
| `WebSol__Database__PromotionSecretName` | `secret-col-satelite-api_integracion_prod` |
| `WebSol__Database__PromotionResultadoSecretName` | `secret-col-satelite-api_integracion_prod` |

5. Health check container:

| **Campo** | **Valor** |
|--|--|
| Command | `CMD-SHELL,curl -f http://localhost:8080/health \|\| exit 1` |
| Interval | 30 |
| Timeout | 5 |
| Start period | 60 |

6. Logging:

| **Campo** | **Valor** |
|--|--|
| Log driver | awslogs |
| awslogs-group | `/ecs/ecstskdef-col-satelite-api_integracion` |
| awslogs-region | `us-east-1` |
| awslogs-stream-prefix | `ecs` |

7. Click **Create**

‼️  **IMPORTANTE:** El container corre como usuario non-root. Puerto **8080** es obligatorio dentro del container. NO bajar a 80.

----------------------------------------------------------------------------------------------------------------------------------------------

# **ALB + Target Group**

## A. Target Group

1. Ir a **EC2 → Target Groups → Create target group**

| **Campo** | **Valor** |
|--|--|
| Target type | IP addresses |
| Target group name | `tg-col-satelite-api_integracion` |
| Protocol | HTTP |
| Port | **8080** |
| VPC | `<VPC_ID_PROD>` |
| Health check path | `/health` |
| Success codes | 200 |

2. Click **Next → Create**

‼️  **IMPORTANTE:** El puerto del Target Group es **inmutable**. Si necesitas cambiarlo hay que crear uno nuevo.

## B. Application Load Balancer

1. Ir a **EC2 → Load Balancers → Create → Application Load Balancer**

| **Campo** | **Valor** |
|--|--|
| Name | `alb-col-satelite-api_integracion` |
| Scheme | **Internal** |
| VPC | `<VPC_ID_PROD>` |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security groups | `<SG_ALB_PROD>` |
| Listener Protocol | HTTP |
| Listener Port | **80** |
| Default action | Forward → `tg-col-satelite-api_integracion` |

2. Click **Create load balancer** — Anotar ARN del ALB

----------------------------------------------------------------------------------------------------------------------------------------------

# **Amazon ECS — Service**

1. Ir a **ECS → Clusters → `ecscluster-col-satelite-api_integracion` → Services → Create**

| **Campo** | **Valor** |
|--|--|
| Capacity provider | FARGATE |
| Task definition | `ecstskdef-col-satelite-api_integracion` |
| Revision | LATEST |
| Service name | `ecsserv-col-satelite-api_integracion` |
| Desired tasks | **2** |
| VPC | `<VPC_ID_PROD>` |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security group | `<SG_ID_PROD>` |
| Public IP | DISABLED |
| Load balancer | `alb-col-satelite-api_integracion` |
| Container | `contenedor-col-satelite-api_integracion:8080` |
| Target group | `tg-col-satelite-api_integracion` |

2. Click **Create**

‼️  **IMPORTANTE:** El campo `containerPort` del Service es **inmutable**. Si hay error en el puerto hay que eliminar y recrear el Service.

----------------------------------------------------------------------------------------------------------------------------------------------

# **API Gateway**

## A. VPC Link

1. Ir a **API Gateway → VPC Links → Create**

| **Campo** | **Valor** |
|--|--|
| Tipo | VPC link for REST APIs |
| Name | `vpclink-col-satelite-api_integracion` |
| Target ALB | `alb-col-satelite-api_integracion` |
| VPC | `<VPC_ID_PROD>` |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |

2. Click **Create** — Esperar status `AVAILABLE` (~5-10 min) — Anotar VPC Link ID

## B. REST API

1. Ir a **API Gateway → APIs → Create API → REST API**

| **Campo** | **Valor** |
|--|--|
| API name | `apigw-col-satelite-api_integracion` |
| Endpoint Type | **Private** |

‼️  **IMPORTANTE:** **Private**, no Regional. Regional queda expuesto públicamente.

2. Crear recurso raíz `/` → método **ANY** (sin activar Proxy resource).

3. Crear recurso `/{proxy+}`:
   - Actions → Create Resource
   - Activar **"Configure as proxy resource"** → path se autocompleta `{proxy+}`
   - Activar **"Enable API Gateway CORS"** → crea OPTIONS MOCK automático
   - Click Create Resource

4. Configurar integración método **ANY** (en `/` y en `/{proxy+}`):

| **Campo** | **Valor** |
|--|--|
| Integration type | VPC Link |
| Use proxy integration | Yes |
| VPC Link | ID del VPC Link v2 (status `AVAILABLE`) |
| Endpoint URL (raíz) | `http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/` |
| Endpoint URL (proxy) | `http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/{proxy}` |
| Integration Target | `arn:aws:elasticloadbalancing:us-east-1:426985588491:loadbalancer/app/alb-col-satelite-api-integracion/132b1b1db199747e` |
| Timeout | 29000 ms |
| URL path parameters | `proxy` → `method.request.path.proxy` |

5. **Verificar `API key required = True`** en método ANY:
   - Resources → `/{proxy+}` → ANY → Method Request → `API key required`: **True**
   - Repetir para `/` → ANY

‼️  **IMPORTANTE:** Al crear con el toggle Proxy resource, este campo queda **False por defecto**. Si no se cambia a True, la API queda pública sin autenticación.

6. Click **Deploy API** → nuevo stage:

| **Campo** | **Valor** |
|--|--|
| Stage name | `production` |
| Logging level | INFO |

‼️  **IMPORTANTE:** Cualquier cambio requiere un nuevo **Deploy** para tomar efecto.

‼️  **IMPORTANTE:** Usar **REST API v1**, NO HTTP API v2. Con HTTP API v2 el backend recibe `/production/health` y retorna 404.

## C. API Key + Usage Plan

1. Ir a **API Gateway → Usage Plans → Create**

| **Campo** | **Valor** |
|--|--|
| Name | `usageplan-col-satelite-api_integracion_prod` |
| Throttle Rate | 100 req/sec |
| Throttle Burst | 200 |
| Quota | 100000 req/day |
| API Stage | `apigw-col-satelite-api_integracion` / `production` |

2. Ir a **API Gateway → API Keys → Create**

| **Campo** | **Valor** |
|--|--|
| Name | `apikey-col-satelite-api_integracion_prod` |
| API key | Auto-generate |
| Usage Plan | `usageplan-col-satelite-api_integracion_prod` |

3. En el Usage Plan → pestaña **API Keys** → **Add** → asociar la API Key creada

‼️  **IMPORTANTE:** Compartir el valor de la API Key por canal seguro a Jack. NO documentar en este runbook ni Slack/email.

----------------------------------------------------------------------------------------------------------------------------------------------

# **CloudWatch — Log Groups**

1. Ir a **CloudWatch → Log groups → Create**

| **Campo** | **Valor** |
|--|--|
| Log group name | `/ecs/ecstskdef-col-satelite-api_integracion` |
| Retention | 90 días |

2. Repetir para API Gateway:

| **Campo** | **Valor** |
|--|--|
| Log group name | `/aws/apigateway/apigw-col-satelite-api_integracion` |
| Retention | 90 días |

----------------------------------------------------------------------------------------------------------------------------------------------

# **Deploy**

## A. Jack — subir imagen (ya hecho)

La imagen `1.0.0` ya fue subida a ECR PROD `us-east-1`. No requiere acción.

## A. GRANTs DBA — Cafu ejecuta en PROD (`172.31.103.188\RESET,1492`)

```sql
GRANT EXECUTE ON sch_colsat.usp_listar_ejecutivos_cartera              TO app_api_prmoc_satelites;
GRANT EXECUTE ON sch_colsat.usp_reporte_loteria_acumulacion            TO app_api_prmoc_satelites;
GRANT EXECUTE ON sch_colsat.usp_reporte_torneo_ranking                 TO app_api_prmoc_satelites;
GRANT EXECUTE ON sch_colsat.usp_reporte_promociones_mixtas_resultado   TO app_api_prmoc_satelites;
```

**Síntoma si faltan:** `/health/ready` → 200 (DB conecta), endpoints de negocio → 500 con `EXECUTE permission denied`.

----------------------------------------------------------------------------------------------------------------------------------------------

## B. Angelo — actualizar Service ECS

```bash
# 1. Registrar nueva task definition (editar tag imagen si hay nueva versión)
aws ecs register-task-definition \
  --cli-input-json file://taskdef-new.json \
  --region us-east-1 --profile <plataforma-profile>

# 2. Actualizar service
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --task-definition ecstskdef-col-satelite-api_integracion:<REVISION> \
  --force-new-deployment \
  --region us-east-1 --profile <plataforma-profile>

# 3. Verificar smoke
curl -i https://api-integraciones-satelites.casinoatlanticcity.com/health \
  -H "x-api-key: <API_KEY_PROD>"
```
