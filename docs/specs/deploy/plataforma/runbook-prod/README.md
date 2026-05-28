# Runbook Plataforma — Col Satélites Integración PROD

**Versión:** 3.1 · **Fecha:** 2026-05-08 · **Owner:** Jack Aguilar (`jaaguilar@acity.com.pe`)

---

## Índice

| Archivo | Contenido |
|---|---|
| [01-secrets-iam.md](01-secrets-iam.md) | Secrets Manager + IAM Roles |
| [02-ecr-ecs-alb.md](02-ecr-ecs-alb.md) | ECR + ECS Cluster + Task Definition + ALB + ECS Service |
| [03-api-gateway.md](03-api-gateway.md) | VPC Link v2 + REST API + API Key + Custom Domain |
| [04-cloudwatch.md](04-cloudwatch.md) | Log Groups + Alarmas |
| [05-deploy-procedure.md](05-deploy-procedure.md) | Build + push ECR (Jack) + Deploy ECS (Angelo) |
| [06-contingencia.md](06-contingencia.md) | Contingencia + Contactos |

---

## Resumen ejecutivo

| Campo | Valor |
|---|---|
| Servicio | Col Satélites Integración — API REST .NET 10 |
| Owner técnico | Jack Aguilar (`jaaguilar@acity.com.pe`) |
| Cuenta AWS | `426985588491` |
| Región | `us-east-1` |
| Profile CLI (Jack) | `JackAcity` |
| Tipo deploy | Container ECS Fargate detrás de API Gateway REST v1 Private |
| Imagen activa | `ecr-col-satelite-api_integracion:1.0.3` (2026-05-07) |
| Base de datos | SQL Server `172.31.103.188\RESET,1492` — schema `sch_colsat` |
| Custom Domain | `api-integraciones-satelites.casinoatlanticcity.com` |
| Exposición | Pública vía Cloudflare + registro NAME on-premise |
| Auth | API Key vía header `x-api-key` (Usage Plan API Gateway) |
| Convención naming | ADR-006 |

---

## Arquitectura

```
Internet → Cloudflare → ACM TLS → API Gateway REST v1 Private
                                  → VPC Link v2
                                  → ALB interno :80
                                  → Target Group :8080
                                  → ECS Fargate Task :8080
                                  → Secrets Manager (connection strings DB)
                                  → SQL Server PROD 172.31.103.188\RESET,1492
```

| Paso | Componente | Función |
|---|---|---|
| 1 | DNS `casinoatlanticcity.com` | Resuelve vía registro NAME on-premise + Cloudflare |
| 2 | Cloudflare | Proxy público + WAF + TLS edge |
| 3 | ACM Certificate | TLS 1.2 wildcard `*.casinoatlanticcity.com` (us-east-1) |
| 4 | API Gateway REST v1 Private | Valida `x-api-key`, stage `production` |
| 5 | VPC Link v2 | Túnel privado API GW → ALB |
| 6 | ALB interno | Listener HTTP:80 → Target Group :8080 |
| 7 | Target Group | Health check `GET /health`, port 8080 |
| 8 | ECS Fargate Task | Contenedor non-root puerto 8080 |
| 9 | Secrets Manager | Connection strings DB en runtime |
| 10 | SQL Server PROD | TCP 1492 outbound desde tasks |

**Mapa de puertos:**

```
Cloudflare → API GW → VPC Link v2 → ALB :80 → TG :8080 → Container :8080
```

‼️ **IMPORTANTE — Non-root container:** El contenedor corre como `appuser` (non-root). Puerto 8080 es no negociable. NO bajar a 80/443 dentro del container — rompe con `SocketException(13): Permission denied`. El puerto 80 vive solo en el listener del ALB.

---

## Recursos PROD confirmados (2026-05-08)

| Recurso | Nombre / ID | Estado |
|---|---|---|
| ECR | `ecr-col-satelite-api_integracion` | activo |
| ECS Cluster | `ecscluster-col-satelite-api_integracion` | activo |
| ECS Service | `ecsserv-col-satelite-api_integracion` | activo |
| Task Definition | `ecstskdef-col-satelite-api_integracion` | activo |
| ALB | `alb-col-satelite-api-integracion` | active (internal) |
| ALB DNS | `internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com` | — |
| ALB ARN | `arn:aws:elasticloadbalancing:us-east-1:426985588491:loadbalancer/app/alb-col-satelite-api-integracion/132b1b1db199747e` | — |
| Target Group | `tg-col-satelite-api-integracion` | activo |
| API Gateway | `904mdjq8nl` (Private) | activo |
| VPC Link v2 | `r21bz2` | AVAILABLE |
| Secret | `secret-col-satelite-api_integracion_prod` | activo |
| Task Role | `role-col-prod-ecs-satelites_api_integracion` | activo |

---

## Recursos proveídos por Plataforma (Angelo)

VPC, Subnets privadas, Security Groups, IAM Roles, ECR repository, Log Groups. En las secciones aparecen como placeholders (`<EXECUTION_ROLE_ARN>`, `<TASK_ROLE_ARN>`, `<SG_ID_PROD>`, `<SG_ALB_PROD>`, `<VPC_ID_PROD>`, `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>`). Reemplazar con valores reales al ejecutar.

---

## Incidentes PROD 2026-05-08 — lecciones documentadas

| # | Síntoma | Causa raíz | Sección |
|---|---|---|---|
| 1 | Todos los endpoints 500, `/health` también | VPC Link integración rota en API GW — `InternalServerErrorException` nivel API GW | [03-api-gateway.md](03-api-gateway.md) |
| 2 | Endpoints de negocio 500, `/health` 200 | IAM Task Role sin `secretsmanager:GetSecretValue` | [01-secrets-iam.md](01-secrets-iam.md) |
| 3 | DB connection string inválida | Doble backslash `\\RESET` en JSON del secret (editor consola) | [01-secrets-iam.md](01-secrets-iam.md) |
| 4 | API pública sin autenticación | `API key required = False` por defecto al crear proxy resource | [03-api-gateway.md](03-api-gateway.md) |
| 5 | SP EXECUTE permission denied | GRANTs DBA no aplicados en servidor PROD | [06-contingencia.md](06-contingencia.md) |
