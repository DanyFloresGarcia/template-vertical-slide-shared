# 03 — API Gateway

[← 02 ECR + ECS + ALB](02-ecr-ecs-alb.md) · [→ 04 CloudWatch](04-cloudwatch.md)

---

## VPC Link v2

1. API Gateway → VPC Links → Create.
2. Tipo: **VPC link for REST APIs**.

| Campo | Valor |
|---|---|
| Name | `vpclink-col-satelite-api_integracion` |
| VPC | `<VPC_ID_PROD>` |
| Subnets | `<SUBNET_PRIVATE_AZ_A>`, `<SUBNET_PRIVATE_AZ_B>` |
| Security groups | `<SG_ID_PROD>` |

3. Click **Create**. Esperar status `AVAILABLE` (~5-10 min). Anotar VPC Link ID.

‼️ **IMPORTANTE:** Usar **VPC Link v2**, no v1. VPC Link v1 requiere NLB y NO aplica aquí. VPC Link v2 acepta ALB directamente via `integrationTarget`. VPC Link v1 con NLB extra requiere permisos adicionales que Plataforma típicamente no tiene.

**Verificar estado antes de continuar:**
```bash
aws apigatewayv2 get-vpc-links --region us-east-1
# VpcLinkStatus debe ser AVAILABLE
```

---

## REST API + API Key + Usage Plan

### A. Crear REST API

1. API Gateway → APIs → Create API → **REST API** (NO HTTP API v2).

| Campo | Valor |
|---|---|
| API name | `apigw-col-satelite-api_integracion` |
| Description | `API REST PROD Col Satélites Integración` |
| Endpoint Type | **Private** |

‼️ **IMPORTANTE:** Usar **Private**, no Regional. Private = solo accesible desde dentro del VPC vía VPC Interface Endpoint. Regional quedaría expuesto públicamente sin control de red.

### B. Crear recursos

**Paso 1 — Recurso raíz `/`:**

- Resources → Actions → **Create Resource**
- Resource name: (vacío), Resource path: `/`
- **NO** activar Proxy resource ni CORS aquí
- Crear método `ANY` en `/` → ver paso C

**Paso 2 — Recurso `/{proxy+}` con CORS automático:**

- Resources → seleccionar `/` → Actions → **Create Resource**
- Activar toggle **"Configure as proxy resource"** → path se autocompleta `{proxy+}`
- Activar checkbox **"Enable API Gateway CORS"**
- Click **Create Resource**

> Esto crea automáticamente el método `OPTIONS` con integración **MOCK** y los headers CORS (`Access-Control-Allow-*`). **No configurar OPTIONS manualmente.**

**Error conocido PROD 2026-05-08:** En la primera versión del runbook se intentó crear OPTIONS manualmente sin integración MOCK — el método quedó sin integración y causaba 5xx en preflight CORS. La solución correcta es activar el checkbox CORS al crear el recurso proxy.

### C. Configurar integración método `ANY`

Repetir para `/` y para `/{proxy+}`:

| Campo | Valor |
|---|---|
| Integration type | VPC Link |
| Use proxy integration | Yes |
| Method | ANY |
| VPC Link | ID del VPC Link v2 creado en paso anterior (verificar `AVAILABLE`) |
| Endpoint URL (raíz `/`) | `http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/` |
| Endpoint URL (proxy `/{proxy+}`) | `http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/{proxy}` |
| Integration Target | `arn:aws:elasticloadbalancing:us-east-1:426985588491:loadbalancer/app/alb-col-satelite-api-integracion/132b1b1db199747e` |
| Integration timeout | 29000 ms |
| URL path parameters | `proxy` → `method.request.path.proxy` |

‼️ **IMPORTANTE:** El campo `Integration Target` con el ALB ARN solo funciona con VPC Link v2 y AWS CLI ≥ 2.34.38. Si la consola no muestra este campo, usar CLI.

**Diagnóstico VPC Link roto:** Si todos los endpoints devuelven `{"message":"Internal server error"}` con header `x-amzn-ErrorType: InternalServerErrorException` — incluyendo `/health` — el problema es la integración VPC Link, NO el contenedor. Verificar:
1. VPC Link existe y está en estado `AVAILABLE`
2. `integrationTarget` apunta al ALB ARN correcto
3. Endpoint URL contiene el DNS del ALB correcto
4. El stage fue re-deployado tras el cambio

Curl de diagnóstico (directo al ALB, bypaseando API GW):
```bash
curl http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/health
# Si responde 200 → contenedor sano, problema en integración API GW
# Si no responde → problema en ALB/ECS
```

### D. Verificar `API key required` en método `ANY`

- Resources → `/{proxy+}` → `ANY` → **Method Request**
- `API key required`: **True**
- Repetir para `/` → `ANY`

‼️ **IMPORTANTE:** Al crear el recurso con el toggle "Proxy resource", el campo `API key required` queda en **False por defecto**. Debe cambiarse manualmente a **True** o los endpoints quedan públicos sin autenticación.

**Error conocido PROD 2026-05-08:** Se omitió este paso en la configuración inicial — la API quedó accesible sin x-api-key. Corregir antes de go-live.

### E. Verificar CORS en OPTIONS (auto-generado)

| Campo | Valor esperado |
|---|---|
| Access-Control-Allow-Headers | `*` |
| Access-Control-Allow-Methods | `GET,POST,PUT,DELETE,PATCH,OPTIONS` |
| Access-Control-Allow-Origin | `<FRONTEND_URLS_PROD>` |

‼️ **IMPORTANTE:** NO usar `*` en `Access-Control-Allow-Origin` en Producción. Plataforma + Dany definen las URLs reales del frontend. `Access-Control-Allow-Methods` no debe incluir `ANY` — no es un verbo HTTP válido.

### F. Deploy stage `production`

1. Actions → **Deploy API** → Stage: `production` → Deploy.

| Campo | Valor |
|---|---|
| Stage name | `production` |
| Logging level | INFO |
| Access logging | Habilitado, formato JSON estructurado |

‼️ **IMPORTANTE — REST v1 sobre HTTP v2:** Con HTTP API v2 + stage nombrado, el backend recibe `/production/health` → 404 (el stage no se stripea del path). REST API v1 stripea el prefijo correctamente. Por eso se usa REST v1.

‼️ **IMPORTANTE:** Cualquier cambio en Resources, Methods o Integrations requiere un nuevo **Deploy** para tomar efecto.

### G. API Key + Usage Plan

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

‼️ **IMPORTANTE:** Plataforma genera la API Key, asocia al Usage Plan, y comparte el valor por canal seguro al owner técnico (Jack). **NO documentar el valor de la API Key en este runbook ni en Slack/email.**

---

## ACM Certificate + Custom Domain

### ACM Certificate

‼️ **IMPORTANTE:** El certificado debe estar en `us-east-1`.

1. Certificate Manager → Request a certificate → Public certificate.

| Campo | Valor |
|---|---|
| Domain names | `*.casinoatlanticcity.com` |
| Validation method | DNS validation |
| Key algorithm | RSA 2048 |

2. Crear CNAME records de validación en Cloudflare (zona `casinoatlanticcity.com`).
3. Esperar status **Issued**. Anotar ARN.

### Custom Domain en API Gateway

1. API Gateway → Custom domain names → Create.

| Campo | Valor |
|---|---|
| Domain name | `api-integraciones-satelites.casinoatlanticcity.com` |
| Endpoint type | Regional |
| Minimum TLS version | TLS 1.2 (consola: TLS_2_0) |
| Mutual TLS | Disabled |
| ACM certificate | ARN del paso anterior |

2. API mappings:

| Campo | Valor |
|---|---|
| API | `apigw-col-satelite-api_integracion` |
| Stage | `production` |
| Path | (vacío — base path raíz) |

3. Anotar **Regional domain name** (`d-xxxxxxxxxx.execute-api.us-east-1.amazonaws.com`) y **Regional hosted zone ID**.

### Cloudflare + DNS on-premise

‼️ **IMPORTANTE:** Plataforma + Seguridad coordina la creación del registro.

| Campo | Valor |
|---|---|
| Type | NAME (motor DNS on-premise) + CNAME proxied (Cloudflare) |
| Name | `api-integraciones-satelites.casinoatlanticcity.com` |
| Value | Regional domain name del paso anterior |
| TTL | 300 |
| Cloudflare proxy | Enabled (orange cloud) — WAF + TLS edge |
