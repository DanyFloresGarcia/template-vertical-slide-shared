# 02 — ECR + ECS + ALB

[← 01 Secrets + IAM](01-secrets-iam.md) · [→ 03 API Gateway](03-api-gateway.md)

---

## Amazon ECR

‼️ **IMPORTANTE:** Plataforma (Angelo) o Dany crean el repositorio. Jack solo sube la imagen vía `docker push` (ver [05-deploy-procedure.md](05-deploy-procedure.md)).

| Campo | Valor |
|---|---|
| Repository name | `ecr-col-satelite-api_integracion` |
| Region | `us-east-1` |
| Visibility | Private |
| Image tag mutability | **IMMUTABLE** |
| Encryption | AES-256 |
| Scan on push | Enabled |
| URI completa | `426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion` |

**Lifecycle policy recomendada:**

| Campo | Valor |
|---|---|
| Rule priority | 1 |
| Rule description | Mantener últimas 10 imágenes tagged |
| Image status | Tagged |
| Tag pattern matching | `*` |
| Match criteria | Image count more than 10 |
| Rule action | Expire |

‼️ **IMPORTANTE:** Mutability **IMMUTABLE**. Con `MUTABLE`, un re-push del mismo tag mueve el target silenciosamente. Con `IMMUTABLE`, cada versión tiene tag único (`1.0.0`, `1.0.1`, etc.) y digest reproducible. Tag inicial PROD: `1.0.0`. NO usar `:latest` en Producción.

---

## Amazon ECS — Cluster

1. ECS → Clusters → Create cluster.

| Campo | Valor |
|---|---|
| Cluster name | `ecscluster-col-satelite-api_integracion` |
| Infrastructure | AWS Fargate (serverless) |
| Monitoring | Container Insights (recomendado) |
| Tags | `Environment=production`, `Project=col-satelites-integracion`, `Owner=jack-aguilar` |

---

## Amazon ECS — Task Definition

1. ECS → Task Definitions → Create new task definition.

**Configuración general:**

| Campo | Valor |
|---|---|
| Task definition family | `ecstskdef-col-satelite-api_integracion` |
| Launch type | AWS Fargate |
| Operating system / Architecture | Linux/X86_64 |
| Network mode | awsvpc |
| Task size — CPU | 1024 (1 vCPU) |
| Task size — Memory | 3072 MB |
| Task role | `<TASK_ROLE_ARN>` |
| Task execution role | `<EXECUTION_ROLE_ARN>` |

**Container definition:**

| Campo | Valor |
|---|---|
| Container name | `contenedor-col-satelite-api_integracion` |
| Image URI | `426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0` |
| Essential | Yes |
| Container port | **8080** |
| Protocol | TCP |
| App protocol | HTTP |

**Environment variables:**

| Variable | Valor | Notas |
|---|---|---|
| `ASPNETCORE_URLS` | `http://+:8080` | Coincide con container port |
| `ASPNETCORE_ENVIRONMENT` | `Production` | |
| `AWS_REGION` | `us-east-1` | |
| `WebSol__Database__PromotionSecretName` | `secret-col-satelite-api_integracion_prod` | **Nombre, NO ARN** |
| `WebSol__Database__PromotionResultadoSecretName` | `secret-col-satelite-api_integracion_prod` | **Nombre, NO ARN** |

> Usando nombre del secret, no el ARN. El parámetro `SecretId` acepta ambos. `AWS_REGION=us-east-1` fijo resuelve sin ambigüedad. La IAM policy usa wildcard `_prod-*` que cubre el suffix random de AWS. Si Plataforma prefiere ARN: `arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-XXXXXX`.

**Health check (container-level):**

| Campo | Valor |
|---|---|
| Command | `CMD-SHELL,curl -f http://localhost:8080/health \|\| exit 1` |
| Interval | 30 |
| Timeout | 5 |
| Retries | 3 |
| Start period | 60 |

**Logging:**

| Campo | Valor |
|---|---|
| Log driver | awslogs |
| awslogs-group | `/ecs/ecstskdef-col-satelite-api_integracion` |
| awslogs-region | `us-east-1` |
| awslogs-stream-prefix | `ecs` |

‼️ **IMPORTANTE:** Container port **8080** no negociable (non-root user `appuser`). NO bajar a 80/443. Ver mapa de puertos en README.

---

## Application Load Balancer + Target Group

### Target Group

1. EC2 → Target Groups → Create target group.

| Campo | Valor |
|---|---|
| Target type | IP addresses |
| Target group name | `tg-col-satelite-api_integracion` |
| Protocol | HTTP |
| Port | **8080** |
| VPC | `<VPC_ID_PROD>` |
| Protocol version | HTTP1 |

**Health checks:**

| Campo | Valor |
|---|---|
| Health check protocol | HTTP |
| Health check path | `/health` |
| Healthy threshold | 2 |
| Unhealthy threshold | 3 |
| Timeout | 5 |
| Interval | 30 |
| Success codes | 200 |

‼️ **IMPORTANTE:** Puerto del Target Group es **inmutable**. Si hay error: crear TG nuevo, actualizar listener ALB, borrar viejo.

### Application Load Balancer

1. EC2 → Load Balancers → Create → **Application Load Balancer**.

| Campo | Valor |
|---|---|
| Name | `alb-col-satelite-api_integracion` |
| Scheme | **Internal** |
| IP address type | IPv4 |
| VPC | `<VPC_ID_PROD>` |
| Mappings | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security groups | `<SG_ALB_PROD>` |

**Listener:**

| Campo | Valor |
|---|---|
| Protocol | HTTP |
| Port | **80** |
| Default action | Forward → `tg-col-satelite-api_integracion` |

Anotar ARN del ALB (necesario para VPC Link integration en [03-api-gateway.md](03-api-gateway.md)).

### Security Group ALB — `<SG_ALB_PROD>` (lo crea Plataforma)

| Dirección | Protocolo | Puerto | Origen/Destino | Razón |
|---|---|---|---|---|
| Inbound | TCP | 80 | VPC CIDR | Tráfico desde API Gateway VPC Link |
| Outbound | TCP | 8080 | `<SG_ID_PROD>` | Forward al SG de tasks ECS |

### Security Group ECS — `<SG_ID_PROD>` (lo crea Plataforma)

| Dirección | Protocolo | Puerto | Origen/Destino | Razón |
|---|---|---|---|---|
| Inbound | TCP | 8080 | `<SG_ALB_PROD>` | Tráfico desde ALB |
| Outbound | TCP | 443 | `0.0.0.0/0` | ECR pull, Secrets Manager, CloudWatch |
| Outbound | TCP | 1492 | CIDR DB PROD | SQL Server connection |

‼️ **IMPORTANTE:** Scheme **Internal** — el único punto de entrada desde Internet es API Gateway vía Cloudflare.

---

## Amazon ECS — Service

1. ECS → Clusters → `ecscluster-col-satelite-api_integracion` → Services → Create.

| Campo | Valor |
|---|---|
| Compute options | Capacity provider strategy → FARGATE |
| Application type | Service |
| Task definition family | `ecstskdef-col-satelite-api_integracion` |
| Task definition revision | LATEST |
| Service name | `ecsserv-col-satelite-api_integracion` |
| Desired tasks | **2** |

**Networking:**

| Campo | Valor |
|---|---|
| VPC | `<VPC_ID_PROD>` |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security group | `<SG_ID_PROD>` |
| Public IP | DISABLED |

**Load balancing:**

| Campo | Valor |
|---|---|
| Load balancer type | Application Load Balancer |
| Load balancer | `alb-col-satelite-api_integracion` |
| Container to load balance | `contenedor-col-satelite-api_integracion:8080` |
| Target group | `tg-col-satelite-api_integracion` |

**Deployment options:**

| Campo | Valor |
|---|---|
| Deployment type | Rolling update |
| Min healthy percent | 100 |
| Max percent | 200 |

‼️ **IMPORTANTE:** El campo `loadBalancers.containerPort` es **inmutable** post-creación. Si hay error en el puerto: eliminar y recrear el Service.

‼️ **IMPORTANTE:** Desired tasks = **2** para HA mínima en Producción (una por AZ). Diferente de QA (desired=1).
