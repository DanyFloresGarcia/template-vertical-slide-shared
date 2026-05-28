---
title: "Runbook Plataforma — Col Satélites Integración"
subtitle: "Provisioning AWS · Producción us-east-1"
author: "Jack Aguilar"
date: "2026-05-07"
---

<div class="title-page">
<p class="tp-casino">ATLANTIC CITY CASINO</p>
<p class="tp-service">Col Satélites Integración</p>
<p class="tp-doc">Runbook Plataforma<br>Provisioning AWS &nbsp;·&nbsp; Producción us-east-1</p>
<p class="tp-meta">Versión 3.0 &nbsp;·&nbsp; 2026-05-07</p>
<p class="tp-author">Jack Aguilar &nbsp;·&nbsp; jaaguilar@acity.com.pe</p>
<p class="tp-confidential">Confidencial — Uso interno</p>
</div>

# 1. Resumen ejecutivo

| Campo | Valor |
|---|---|
| Servicio | Col Satélites Integración — API REST .NET 10 |
| Owner técnico | Jack Aguilar (`jaaguilar@acity.com.pe`) |
| Cuenta AWS | `426985588491` |
| Región | `us-east-1` |
| Profile CLI (Jack) | `JackAcity` |
| Tipo deploy | Container ECS Fargate detrás de API Gateway REST v1 |
| Imagen | `ecr-col-satelite-api_integracion:1.0.3` (activa PROD 2026-05-07; semver inmutable) |
| Base de datos | SQL Server `172.31.103.188\RESET,1492` — schema `sch_colsat` |
| Custom Domain | `api-integraciones-satelites.casinoatlanticcity.com` |
| Exposición | Pública vía Cloudflare + registro NAME on-premise |
| Auth | API Key vía header `x-api-key` (Usage Plan API Gateway) |
| Convención naming | ADR-006 (supersedes ADR-001) |
| Versión runbook | v3.0 |

⚠️ **ACCIÓN URGENTE PROD 2026-05-07 — 500 en todos los endpoints de negocio:** El Task Role `role-col-prod-ecs-satelites_api_integracion` no tiene `secretsmanager:GetSecretValue` sobre el secret PROD. Aplicar policy IAM + `force-new-deployment` antes de smoke test. Ver §3.2 para el JSON listo para pegar.

‼️ **IMPORTANTE:** Cuenta AWS Producción confirmada por Dany Flores: misma cuenta `426985588491` que QA. Región distinta: `us-east-1` (PROD) vs `us-west-2` (QA).

‼️ **IMPORTANTE:** Naming sigue ADR-006 (Producción). Convención: `{servicio}-col-satelite-api_integracion[_prod]`. Guiones separan segmentos, underscores dentro de `nombre_personalizado` (incluyendo sufijo entorno). Ver `docs/adr/ADR-006-naming-convention-prod-plataforma.md`.

<div class="page-break"></div>

# 2. Arquitectura

Request flow end-to-end de Internet a base de datos:

![Infra AWS PROD — request flow](../../architecture/diagrams/deploy/01-infra-aws.png)

| Paso | Componente | Función |
|---|---|---|
| 1 | DNS `casinoatlanticcity.com` | Resuelve `api-integraciones-satelites.casinoatlanticcity.com` vía registro NAME on-premise + Cloudflare |
| 2 | Cloudflare | Proxy público + WAF + TLS edge |
| 3 | ACM Certificate | TLS 1.2 wildcard `*.casinoatlanticcity.com` (en `us-east-1`) |
| 4 | API Gateway REST v1 | Valida `x-api-key`, stage `production` |
| 5 | VPC Link v2 | Túnel privado API GW → ALB |
| 6 | ALB interno | Listener HTTP:**80** → Target Group :**8080** |
| 7 | Target Group | Health check `GET /health` en target type `ip`, port `8080` |
| 8 | ECS Fargate Task | Contenedor non-root puerto **8080** |
| 9 | Secrets Manager | Connection strings DB inyectadas en startup |
| 10 | ECR | Imagen `1.0.0` pulleada al deploy |
| 11 | CloudWatch Logs | Stdout/stderr + métricas |
| 12 | SQL Server PROD | TCP 1492 outbound desde tasks |

**Mapa puertos (decisión final):**

```
Internet → Cloudflare → API Gateway → VPC Link v2 → ALB :80 → TG :8080 → Container :8080
```

| Capa | Puerto | Razón |
|---|---|---|
| ALB Listener | `80` | Puerto externo facing (Dany OBS-10) |
| Target Group | `8080` | Puerto interno hacia container |
| Container | `8080` | Non-root (`appuser`). Puertos <1024 requieren root o `NET_BIND_SERVICE` |
| `ASPNETCORE_URLS` | `http://+:8080` | Coincide con container port |

‼️ **IMPORTANTE:** El contenedor corre como usuario `appuser` (non-root). Puerto **8080** es no negociable a nivel container. NO bajar a 80/443 dentro del container — rompe con `SocketException(13): Permission denied`. El puerto 80 vive **solo** en el listener del ALB.

<div class="page-break"></div>

# 3. Provisioning paso a paso

‼️ **IMPORTANTE — RECURSOS PROVEÍDOS POR PLATAFORMA (Angelo):**
> VPC, Subnets privadas, Security Groups, IAM Roles (Execution + Task), ECR repository, y nombramiento de Log Groups los crea y nombra el equipo Plataforma. En este runbook aparecen como **placeholders** (`<EXECUTION_ROLE_ARN>`, `<TASK_ROLE_ARN>`, `<SG_ID_PROD>`, `<SG_ALB_PROD>`, `<VPC_ID_PROD>`, `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>`). Reemplazar con valores reales al ejecutar.
>
> Permisos requeridos para esos recursos están documentados en cada sección para que Plataforma los configure.

## 3.1 AWS Secrets Manager

Almacena connection strings DB inyectadas en runtime al contenedor.

1. Ir a Consola AWS → Secrets Manager → Store a new secret.
2. Tipo: **Other type of secret** → **Plaintext**.
3. Pegar JSON (con password real provisto por DBA Cafu):

```json
{
  "CONNECTION_PROMOTION_DB": "Server=172.31.103.188\\RESET,1492;Database=bd_promocion_ejecucion;User Id=app_api_prmoc_satelites;Password=<PWD_DB_PROD>;TrustServerCertificate=true",
  "CONNECTION_PROMOTION_RESULTADO_DB": "Server=172.31.103.188\\RESET,1492;Database=bd_promocion_resultado;User Id=app_api_prmoc_satelites;Password=<PWD_DB_PROD>;TrustServerCertificate=true"
}
```

‼️ **IMPORTANTE — Backslash en nombre de servidor:** En JSON, `\\` representa un solo `\` en el valor real. El nombre del servidor debe quedar como `172.31.103.188\RESET,1492` (un solo backslash). Si al pegar en la consola AWS (editor Plaintext) se escribe `\\RESET` literalmente, la conexión fallará porque el driver SQL recibirá `172.31.103.188\\RESET` (doble backslash → host inválido). Verificar: en el editor de la consola debe verse `\RESET`, no `\\RESET`.

4. Configuración:

| Campo | Valor |
|---|---|
| Secret name | `secret-col-satelite-api_integracion_prod` |
| Encryption key | `aws/secretsmanager` (default) |
| Automatic rotation | Disabled (revisar luego con Cafu) |

5. Click **Store**. Anotar ARN del secret.

‼️ **IMPORTANTE:** Plataforma + DBA Cafu proveen password DB PROD. NO documentar valor en este runbook ni en Slack/email. Compartir solo por canal seguro al owner técnico (Jack).

‼️ **IMPORTANTE:** Si actualizas el secret vía AWS CLI, el archivo JSON debe estar en **UTF-8 sin BOM**. PowerShell `Out-File -Encoding utf8` añade BOM e invalida el JSON. Usar:

```powershell
[System.IO.File]::WriteAllText("secret.json", $json, [System.Text.UTF8Encoding]::new($false))
aws secretsmanager put-secret-value `
  --secret-id secret-col-satelite-api_integracion_prod `
  --secret-string file://secret.json `
  --region us-east-1 --profile JackAcity
```

<div class="page-break"></div>

## 3.2 AWS IAM (permisos requeridos — roles los crea Plataforma)

‼️ **IMPORTANTE:** Plataforma (Angelo) crea y nombra los IAM Roles. Este runbook documenta los **permisos requeridos** para cada role. Los nombres reales y ARNs los provee Plataforma. Aquí aparecen como `<EXECUTION_ROLE_ARN>` y `<TASK_ROLE_ARN>`.

### A. Execution Role — `<EXECUTION_ROLE_ARN>`

Lo usa AWS infra para arrancar la task (pull image ECR, escribir logs). **No** necesita Secrets Manager — la app llama SDK en runtime, no vía inyección de task definition.

**Permisos requeridos:**

| Acción | Recurso | Razón |
|---|---|---|
| `ecr:GetAuthorizationToken` | `*` | Login ECR |
| `ecr:BatchCheckLayerAvailability` | `arn:aws:ecr:us-east-1:426985588491:repository/ecr-col-satelite-api_integracion` | Pull layers |
| `ecr:GetDownloadUrlForLayer` | mismo | Pull layers |
| `ecr:BatchGetImage` | mismo | Pull image |
| `logs:CreateLogStream` | `arn:aws:logs:us-east-1:426985588491:log-group:/ecs/ecstskdef-col-satelite-api_integracion:*` | Stream stdout |
| `logs:PutLogEvents` | mismo | Push log events |

Equivalente managed: `AmazonECSTaskExecutionRolePolicy` (cubre ECR + Logs).

### B. Task Role — `<TASK_ROLE_ARN>`

Lo usa el código de la app para llamadas AWS SDK en runtime.

**Permisos requeridos:**

| Acción | Recurso | Razón |
|---|---|---|
| `secretsmanager:GetSecretValue` | `arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-*` | `SqlConnectionFactory` llama `GetSecretValueAsync` en cada request de negocio via `AwsSecretsService` |

> **Síntoma si falta:** container arranca, `/health` responde 200, endpoints de negocio devuelven 500. Causa: `AmazonSecretsManagerException` al intentar leer connection string DB.

**Policy inline (pegar en IAM console → Roles → `role-col-prod-ecs-satelites_api_integracion` → Add permissions → Create inline policy → JSON):**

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

> El sufijo `-*` cubre el random suffix de 6 chars que AWS agrega al ARN del secret.

⚠️ **Incidente PROD 2026-05-07 — resuelto 2026-05-08:** Este permiso faltaba en el Task Role inicial. Síntoma: `/health` → 200, todos los endpoints de negocio → 500. Plataforma aplicó la policy inline y ejecutó `force-new-deployment`. Confirmado resuelto: `/health/ready` → 200 `{"status":"Ready","details":{"database":"Connected"}}` post-fix.

‼️ **IMPORTANTE:** NO reutilizar un solo role para execution + task (anti-pattern least-privilege). Mantener separados.

<div class="page-break"></div>

## 3.3 Amazon ECR (repo lo crean Plataforma/Dany — Jack sube imagen)

‼️ **IMPORTANTE:** Plataforma (Angelo) o Dany crean el repositorio ECR con el nombre y configuración indicados. Jack solo sube la imagen vía `docker push` (ver §4.1).

**Configuración del repositorio:**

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
| Rule description | `Mantener últimas 10 imágenes tagged` |
| Image status | Tagged |
| Tag pattern matching | `*` |
| Match criteria | Image count more than 10 |
| Rule action | Expire |

‼️ **IMPORTANTE:** Mutability **IMMUTABLE** (no `MUTABLE`). Razón: con `MUTABLE`, un re-push del mismo tag mueve el target silenciosamente. Con `IMMUTABLE`, cada versión tiene tag único (`1.0.0`, `1.0.1`, etc.) y digest reproducible.

‼️ **IMPORTANTE:** El tag inicial PROD es `1.0.0` (semver). NO usar `:latest` en Producción.

<div class="page-break"></div>

## 3.4 Amazon ECS — Cluster

1. Ir a Consola AWS → ECS → Clusters → Create cluster.
2. Llenar:

| Campo | Valor |
|---|---|
| Cluster name | `ecscluster-col-satelite-api_integracion` |
| Infrastructure | AWS Fargate (serverless) |
| Monitoring | Use Container Insights (opcional, recomendado) |
| Tags | `Environment=production`, `Project=col-satelites-integracion`, `Owner=jack-aguilar` |

3. Click **Create**.

<div class="page-break"></div>

## 3.5 Amazon ECS — Task Definition

1. Ir a ECS → Task Definitions → Create new task definition.
2. Configuración general:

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

3. Container definition:

| Campo | Valor |
|---|---|
| Container name | `contenedor-col-satelite-api_integracion` |
| Image URI | `426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0` |
| Essential | Yes |
| Container port | **8080** |
| Protocol | TCP |
| App protocol | HTTP |

4. Environment variables:

| Variable | Valor | Notas |
|---|---|---|
| `ASPNETCORE_URLS` | `http://+:8080` | Coincide con container port |
| `ASPNETCORE_ENVIRONMENT` | `Production` | |
| `AWS_REGION` | `us-east-1` | |
| `WebSol__Database__PromotionSecretName` | `secret-col-satelite-api_integracion_prod` | **Nombre, NO ARN** |
| `WebSol__Database__PromotionResultadoSecretName` | `secret-col-satelite-api_integracion_prod` | **Nombre, NO ARN** |

‼️ **IMPORTANTE — ¿Nombre o ARN? (Respuesta a consulta Dany Flores 2026-05-07):**

Estamos usando **nombre del secret**, no el ARN. Justificación técnica:

- El parámetro `SecretId` de la API Secrets Manager acepta tanto ARN como nombre ([AWS API Reference](https://docs.aws.amazon.com/secretsmanager/latest/apireference/API_GetSecretValue.html)).
- `AWS_REGION=us-east-1` está fijo en env vars → el SDK resuelve sin ambigüedad de región.
- La IAM policy (§3.2) usa wildcard `secret:secret-col-satelite-api_integracion_prod-*` que cubre el suffix random de 6 caracteres que Secrets Manager appendea al crear el secret ([AWS IAM policies for Secrets Manager](https://docs.aws.amazon.com/secretsmanager/latest/userguide/auth-and-access_iam-policies.html)).
- El código (`AwsSecretsService.cs`) pasa el valor directamente a `new GetSecretValueRequest { SecretId = secretName }` sin parsing — acepta nombre o ARN indistintamente.

**Caveat conocido:** AWS recomienda full ARN con suffix en task definitions ECS para evitar edge cases con nombres terminados en hyphen+6chars. Nuestro nombre termina en `_prod` (underscore, no hyphen), por lo que **no cae en ese edge case**. La decisión es segura.

Si Plataforma prefiere full ARN por consistencia organizacional, basta reemplazar el valor de ambas env vars por el ARN completo `arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-XXXXXX`. El código soporta ambos formatos.

5. Health check (container-level):

| Campo | Valor |
|---|---|
| Command | `CMD-SHELL,curl -f http://localhost:8080/health || exit 1` |
| Interval | 30 |
| Timeout | 5 |
| Retries | 3 |
| Start period | 60 |

6. Logging:

| Campo | Valor |
|---|---|
| Log driver | awslogs |
| awslogs-group | `/ecs/ecstskdef-col-satelite-api_integracion` (confirmar nombre con Plataforma) |
| awslogs-region | `us-east-1` |
| awslogs-stream-prefix | `ecs` |

7. Click **Create**.

‼️ **IMPORTANTE:** Container port **8080** es no negociable (non-root user `appuser`). NO bajar a 80/443. El puerto 80 facing externo vive en el listener del ALB (§3.6), no en el container.

<div class="page-break"></div>

## 3.6 Application Load Balancer + Target Group

### A. Target Group

1. Ir a EC2 → Target Groups → Create target group.
2. Llenar:

| Campo | Valor |
|---|---|
| Target type | IP addresses |
| Target group name | `tg-col-satelite-api_integracion` |
| Protocol | HTTP |
| Port | **8080** |
| VPC | `<VPC_ID_PROD>` |
| Protocol version | HTTP1 |

3. Health checks:

| Campo | Valor |
|---|---|
| Health check protocol | HTTP |
| Health check path | `/health` |
| Healthy threshold | 2 |
| Unhealthy threshold | 3 |
| Timeout | 5 |
| Interval | 30 |
| Success codes | 200 |

4. Click **Next** → skip register targets (lo hace ECS Service) → **Create**.

‼️ **IMPORTANTE:** El puerto del Target Group es **inmutable**. Si necesitas cambiarlo, hay que crear un TG nuevo, actualizar el listener del ALB y borrar el viejo.

### B. Application Load Balancer

1. Ir a EC2 → Load Balancers → Create Load Balancer → **Application Load Balancer**.
2. Llenar:

| Campo | Valor |
|---|---|
| Name | `alb-col-satelite-api_integracion` |
| Scheme | **Internal** |
| IP address type | IPv4 |
| VPC | `<VPC_ID_PROD>` |
| Mappings | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security groups | `<SG_ALB_PROD>` |

3. Listener:

| Campo | Valor |
|---|---|
| Protocol | HTTP |
| Port | **80** |
| Default action | Forward → `tg-col-satelite-api_integracion` |

4. Click **Create load balancer**. Anotar ARN del ALB.

### C. Security Group ALB — `<SG_ALB_PROD>` (lo crea Plataforma)

**Reglas requeridas (Plataforma configura):**

| Dirección | Tipo | Protocolo | Puerto | Origen / Destino | Razón |
|---|---|---|---|---|---|
| Inbound | Custom TCP | TCP | **80** | VPC CIDR (`<VPC_CIDR_PROD>`) | Tráfico desde API Gateway VPC Link |
| Outbound | Custom TCP | TCP | **8080** | `<SG_ID_PROD>` | Forward al SG de tasks ECS |

### D. Security Group ECS — `<SG_ID_PROD>` (lo crea Plataforma)

**Reglas requeridas (Plataforma configura):**

| Dirección | Tipo | Protocolo | Puerto | Origen / Destino | Razón |
|---|---|---|---|---|---|
| Inbound | Custom TCP | TCP | **8080** | `<SG_ALB_PROD>` | Tráfico desde ALB |
| Outbound | HTTPS | TCP | 443 | `0.0.0.0/0` | ECR pull, Secrets Manager, CloudWatch Logs |
| Outbound | Custom TCP | TCP | 1492 | CIDR DB PROD | SQL Server connection |

‼️ **IMPORTANTE:** Scheme **Internal** (no Internet-facing). El único punto de entrada Internet es API Gateway (vía Cloudflare).

‼️ **IMPORTANTE:** Mapa de puertos extremo a extremo:

```
Cloudflare → API GW → VPC Link v2 → ALB :80 → TG :8080 → Container :8080
```

OBS-10 de Dany ("ponle el puerto 80") aplica al **listener del ALB**, NO al container. El container mantiene 8080 por non-root.

<div class="page-break"></div>

## 3.7 Amazon ECS — Service

1. Ir a ECS → Clusters → `ecscluster-col-satelite-api_integracion` → Services → Create.
2. Configuración:

| Campo | Valor |
|---|---|
| Compute options | Capacity provider strategy → FARGATE |
| Application type | Service |
| Task definition family | `ecstskdef-col-satelite-api_integracion` |
| Task definition revision | LATEST |
| Service name | `ecsserv-col-satelite-api_integracion` |
| Service type | Replica |
| Desired tasks | **2** |

3. Networking:

| Campo | Valor |
|---|---|
| VPC | `<VPC_ID_PROD>` |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security group | `<SG_ID_PROD>` |
| Public IP | DISABLED |

4. Load balancing:

| Campo | Valor |
|---|---|
| Load balancer type | Application Load Balancer |
| Load balancer | `alb-col-satelite-api_integracion` |
| Container to load balance | `contenedor-col-satelite-api_integracion:8080` |
| Target group | `tg-col-satelite-api_integracion` |

5. Deployment options:

| Campo | Valor |
|---|---|
| Deployment type | Rolling update |
| Min healthy percent | 100 |
| Max percent | 200 |

6. Click **Create**.

‼️ **IMPORTANTE:** El campo `loadBalancers.containerPort` del Service es **inmutable** post-creación. Si hay error en el puerto, hay que **eliminar y recrear el Service** (anotar la network config antes).

‼️ **IMPORTANTE:** Desired tasks = **2** para HA mínima en Producción (una por AZ). Diferente de QA (desired=1).

<div class="page-break"></div>

## 3.8 API Gateway — VPC Link v2

1. Ir a API Gateway → VPC Links → Create.
2. Tipo: **VPC link for REST APIs**.
3. Llenar:

| Campo | Valor |
|---|---|
| Name | `vpclink-col-satelite-api_integracion` |
| Target NLB / ALB | `alb-col-satelite-api_integracion` |
| VPC | `<VPC_ID_PROD>` |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security groups | `<SG_ID_PROD>` |

4. Click **Create**. Esperar status `AVAILABLE` (~5-10 min). Anotar VPC Link ID.

‼️ **IMPORTANTE:** Crear **VPC Link v2** (REST API), no v1 (NLB-only). Razón: v2 acepta ALB como `integrationTarget`, evita NLB extra. Path B (NLB + VPC Link v1) requiere permisos VPC endpoint services que típicamente Plataforma no concede.

<div class="page-break"></div>

## 3.9 API Gateway — REST API + API Key + Usage Plan

### A. REST API

1. Ir a API Gateway → APIs → Create API → **REST API** (NO HTTP API v2).
2. Llenar:

| Campo | Valor |
|---|---|
| API name | `apigw-col-satelite-api_integracion` |
| Description | `API REST PROD Col Satélites Integración` |
| Endpoint Type | **Private** |

‼️ **IMPORTANTE:** Usar **Private**, no Regional. Private = solo accesible desde dentro del VPC vía VPC Interface Endpoint. Regional quedaría expuesto públicamente.

3. Crear recurso proxy raíz `/`:

   - Resources → Actions → **Create Resource**
   - Resource name: (vacío), Resource path: `/`
   - **NO** activar Proxy resource ni CORS aquí
   - Crear método `ANY` en `/` → ver paso 5

4. Crear recurso `/{proxy+}` con CORS automático:

   - Resources → seleccionar `/` → Actions → **Create Resource**
   - Activar toggle **"Configure as proxy resource"** → path se autocompleta `{proxy+}`
   - Activar checkbox **"Enable API Gateway CORS"**
   - Click **Create Resource**

   > Esto crea automáticamente el método `OPTIONS` con integración **MOCK** y los headers CORS (`Access-Control-Allow-*`). No configurar OPTIONS manualmente.

5. Configurar integración método `ANY` (en `/` y en `/{proxy+}`):

| Campo | Valor |
|---|---|
| Integration type | VPC Link |
| Use proxy integration | Yes |
| Method | ANY |
| VPC Link | VPC Link v2 existente en us-east-1 (verificar estado `AVAILABLE` antes) |
| Endpoint URL (raíz) | `http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/` |
| Endpoint URL (proxy) | `http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/{proxy}` |
| Integration Target | `arn:aws:elasticloadbalancing:us-east-1:426985588491:loadbalancer/app/alb-col-satelite-api-integracion/132b1b1db199747e` |
| Integration timeout | 29000 ms |
| URL path parameters | `proxy` → `method.request.path.proxy` |

   ‼️ **IMPORTANTE:** VPC Link debe ser **v2** (HTTP API VPC Link). VPC Link v1 requiere NLB y no aplica aquí. El campo `Integration Target` con el ALB ARN solo funciona con VPC Link v2 y AWS CLI ≥ 2.34.38.

6. Verificar `API key required` en método `ANY`:

   - Resources → `/{proxy+}` → `ANY` → **Method Request**
   - `API key required`: **True**
   - Repetir para `/` → `ANY`

   ‼️ **IMPORTANTE:** Si se crea el recurso con el toggle "Proxy resource", este campo queda en `False` por defecto. Debe cambiarse manualmente a `True` o los endpoints quedan públicos sin autenticación.

7. CORS — valores en OPTIONS (auto-generados, solo verificar):

| Campo | Valor esperado |
|---|---|
| Access-Control-Allow-Headers | `*` |
| Access-Control-Allow-Methods | `GET,POST,PUT,DELETE,PATCH,OPTIONS` |
| Access-Control-Allow-Origin | `<FRONTEND_URLS_PROD>` |

   ‼️ **IMPORTANTE:** Plataforma + Dany definen las URLs reales del frontend casino para CORS Allow-Origin. **NO usar `*` en Producción.** Actualizar tras designación. `Access-Control-Allow-Methods` no debe incluir `ANY` — ese no es un verbo HTTP válido; usar los verbos explícitos.

8. **Deploy API** → Stage name: `production` → Deploy.

   ‼️ **IMPORTANTE:** Cualquier cambio en Resources, Methods o Integrations requiere un nuevo Deploy para tomar efecto.

### B. Stage `production`

1. Click **Deploy API** → New stage.

| Campo | Valor |
|---|---|
| Stage name | `production` |
| Logging level | INFO |
| Access logging | Habilitado, formato JSON estructurado (`$context.requestId`, `$context.status`, `$context.responseLatency`, etc.) |

‼️ **IMPORTANTE:** Razón de **REST v1 sobre HTTP v2**: con HTTP API v2 + stage nombrado, el backend recibe `/production/health` → 404. REST API v1 stripea el prefijo del path correctamente.

### C. API Key + Usage Plan

1. API Gateway → Usage Plans → Create:

| Campo | Valor |
|---|---|
| Name | `usageplan-col-satelite-api_integracion_prod` |
| Throttle — Rate | 100 req/sec |
| Throttle — Burst | 200 |
| Quota | 100000 req/day |
| API Stages | `apigw-col-satelite-api_integracion` / `production` |

2. API Gateway → API Keys → Create:

| Campo | Valor |
|---|---|
| Name | `apikey-col-satelite-api_integracion_prod` |
| API key | Auto-generate |
| Usage Plan | `usageplan-col-satelite-api_integracion_prod` |

3. Asociar API Key al Usage Plan: Usage Plan → API Keys tab → Add.

‼️ **IMPORTANTE:** Plataforma genera la API Key vía consola AWS, asocia al Usage Plan, y comparte el valor por canal seguro al owner técnico (Jack). **NO documentar el valor de la API Key en este runbook ni en Slack/email.** Solo documentar el procedimiento.

<div class="page-break"></div>

## 3.10 ACM Certificate + Custom Domain (Cloudflare + NAME on-prem)

### A. ACM Certificate

‼️ **IMPORTANTE:** El certificado debe estar en `us-east-1` (misma región que API GW Regional).

1. Ir a Certificate Manager (ACM) → Request a certificate → Public certificate.
2. Llenar:

| Campo | Valor |
|---|---|
| Domain names | `*.casinoatlanticcity.com` |
| Validation method | DNS validation |
| Key algorithm | RSA 2048 |

3. Crear los CNAME records de validación en Cloudflare (zona `casinoatlanticcity.com`).
4. Esperar status **Issued**. Anotar ARN del certificado.

### B. Custom Domain en API Gateway

1. API Gateway → Custom domain names → Create.
2. Llenar:

| Campo | Valor |
|---|---|
| Domain name | `api-integraciones-satelites.casinoatlanticcity.com` |
| Endpoint type | Regional |
| Minimum TLS version | TLS 1.2 (consola: TLS_2_0) |
| Mutual TLS | Disabled |
| ACM certificate | ARN del certificado emitido en paso A |

3. API mappings → Configure:

| Campo | Valor |
|---|---|
| API | `apigw-col-satelite-api_integracion` |
| Stage | `production` |
| Path | (vacío — base path raíz) |

4. Anotar **Regional domain name** (formato `d-xxxxxxxxxx.execute-api.us-east-1.amazonaws.com`) y **Regional hosted zone ID**.

### C. Cloudflare + registro NAME on-premise

‼️ **IMPORTANTE:** Exposición pública vía Cloudflare. Plataforma+Seguridad coordina la creación del registro en zona `casinoatlanticcity.com` y el proxy en Cloudflare.

| Campo | Valor |
|---|---|
| Type | NAME (en motor DNS on-premise) + CNAME proxied (Cloudflare) |
| Name | `api-integraciones-satelites.casinoatlanticcity.com` |
| Value | Regional domain name del paso B.4 |
| TTL | 300 |
| Cloudflare proxy | Enabled (orange cloud) — WAF + TLS edge |

<div class="page-break"></div>

## 3.11 CloudWatch — Log Groups + Alarmas

### A. Log Groups

‼️ **IMPORTANTE:** Nombramiento exacto a confirmar con Plataforma (Angelo). Sugeridos por convención:

1. Ir a CloudWatch → Log groups → Create.

| Campo | Valor |
|---|---|
| Log group name | `/ecs/ecstskdef-col-satelite-api_integracion` |
| Retention setting | 90 días |

2. Repetir para API Gateway access logs:

| Campo | Valor |
|---|---|
| Log group name | `/aws/apigateway/apigw-col-satelite-api_integracion` |
| Retention setting | 90 días |

### B. Alarmas mínimas (3)

Set completo de 10 alarmas en `referencia-operaciones-internas.md` (interno, post-go-live).

| Alarma | Métrica | Threshold | Acción |
|---|---|---|---|
| `ECS-Task-Count-Zero` | `RunningTaskCount` < 1 | 1 min | **CRÍTICA** — page Jack |
| `ALB-5xx-Spike` | `HTTPCode_Target_5XX_Count` > 5 | 1 min | SNS notify |
| `APIGW-5xx-Spike` | `5XXError` > 5 | 1 min | SNS notify |

1. CloudWatch → Alarms → Create alarm para cada métrica.
2. Configurar SNS topic `sns-col-satelite-api_integracion_alarms` con suscripción email `jaaguilar@acity.com.pe`.

‼️ **IMPORTANTE:** Las 3 alarmas son **mínimo go-live**. El set completo de 10 (CPU/memoria, latencias, throttling, anomalías 4xx, secret access denied) se configura post-pase desde el documento interno del equipo Atlantic City.

<div class="page-break"></div>

# 4. Deploy

Deploy split en dos etapas por owner. Jack sube imagen a ECR; Plataforma (Angelo) ejecuta el rollout ECS con su profile y permisos.

## 4.1 Jack — build + push ECR

```bash
# 1. Build imagen Docker (desde raíz del repo)
docker build -t col-satelites-integration:1.0.0 .

# 2. Login ECR (profile JackAcity)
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

‼️ **IMPORTANTE:** Tag semver **inmutable** (`1.0.0`, `1.0.1`, etc.), no `:latest`. Cada digest queda atado a una versión auditable.

## 4.2 Angelo — deploy ECS (referencia)

> Comandos ejecutados por Plataforma con su profile. Documentados aquí para visibilidad y handoff.

```bash
# 5. Registrar nueva task definition
aws ecs describe-task-definition \
  --task-definition ecstskdef-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile> \
  --query "taskDefinition" > taskdef-current.json

# Editar taskdef-current.json: cambiar tag imagen a 1.0.<N>
# Limpiar campos read-only: revision, status, taskDefinitionArn,
#   requiresAttributes, compatibilities, registeredAt, registeredBy
# Guardar UTF-8 SIN BOM como taskdef-new.json

aws ecs register-task-definition \
  --cli-input-json file://taskdef-new.json \
  --region us-east-1 --profile <plataforma-profile>

# 6. Update service
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --task-definition ecstskdef-col-satelite-api_integracion:<NEW_REV> \
  --force-new-deployment \
  --region us-east-1 --profile <plataforma-profile>

# 7. Esperar estabilidad
aws ecs wait services-stable \
  --cluster ecscluster-col-satelite-api_integracion \
  --services ecsserv-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile>

# 8. Verificar target health
aws elbv2 describe-target-health \
  --target-group-arn <TG_ARN_PROD> \
  --region us-east-1 --profile <plataforma-profile> \
  --query "TargetHealthDescriptions[*].{ip:Target.Id,state:TargetHealth.State}"

# 9. Smoke contra custom domain
curl -i https://api-integraciones-satelites.casinoatlanticcity.com/health \
  -H "x-api-key: <API_KEY_PROD>"
```

<div class="page-break"></div>

# 5. Contingencia (pre-pase, NO rollback)

‼️ **IMPORTANTE:** Esta es la primera versión productiva (`1.0.0`). NO existe rollback a versión anterior. La acción de contingencia es **desactivar Fargate** poniendo el service en `desired-count=0`.

## 5.1 Cuándo activar contingencia

| Síntoma | Acción |
|---|---|
| ALB target no pasa health check tras 5 min | Contingencia |
| 5xx spike >5% requests | Contingencia |
| Logs muestran stack trace recurrente | Contingencia |
| Smoke post-deploy falla 1+ endpoints | Contingencia |
| DB connection failures persistentes | Investigar secret + GRANTs DBA antes de contingencia |

## 5.2 Comando — desactivar Fargate

```bash
# Reducir desired tasks a 0 → service queda inactivo, ALB devuelve 503
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --desired-count 0 \
  --region us-east-1 --profile <plataforma-profile>

# Esperar drain
aws ecs wait services-stable \
  --cluster ecscluster-col-satelite-api_integracion \
  --services ecsserv-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile>
```

## 5.3 Reactivación post-fix

```bash
# Tras corregir el problema (nueva imagen, secret, GRANTs, etc.):
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --desired-count 2 \
  --task-definition ecstskdef-col-satelite-api_integracion:<NEW_REV> \
  --force-new-deployment \
  --region us-east-1 --profile <plataforma-profile>
```

‼️ **IMPORTANTE:** En releases futuros (`1.0.1+`), incorporar rollback ECS a revisión previa estable. Para `1.0.0` solo aplica contingencia.

<div class="page-break"></div>

# 6. Contactos

| Rol | Nombre | Cuándo escalar |
|---|---|---|
| Owner técnico / SE | **Jack Aguilar** — `jaaguilar@acity.com.pe` | TODO incidente — primer contacto |
| Líder Técnico | Dany Flores | Bloqueos cross-equipo, pases, alineación |
| Plataforma (deploy ECS, IAM, SG, VPC, ECR repo) | Angelo | Recursos PROD provisionados por Plataforma |
| DBA | Cafu | Permisos DB, performance SP, GRANTs |
| Upstream API (etiquetas-invitado) | Maycol | Endpoint `api-promociones-web` upstream |
| DNS Plataforma + Seguridad | Equipo Plataforma | Cloudflare proxy, registro NAME on-prem |

---

**Fin Runbook v3.0.**
