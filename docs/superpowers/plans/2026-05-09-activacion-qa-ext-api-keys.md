# Plan QA — External API Keys

**Branch**: `feature/websol-invitados` | **Región**: us-west-2

## Inventario

| Recurso | Valor |
|---|---|
| ECS Cluster | `ecs-col-satelite-cluster-api_integracion` |
| ECS Service | `svc-col-satelite-api-integracion` |
| Task def actual | `:5` → nueva `:6` |
| Container | `contenedor-col-satelite-api_integracion` |
| ECR | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion` |
| IAM Role | `role-col-qa-ecs-satelites_api_integracion` |
| Secret ext keys | `secret-col-satelite-api_integracion-apikeys` (ARN: `...-l2zv6y`) |
| Secret DB | `arn:...:secret-col-satelite-api-integracion-GbwHQu` |
| ALB (internal) | `internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com` |
| CloudWatch | `/ecs/task-col-satelite-api_integracion` |

## Secret QA — estructura (✅ ya actualizado)

```json
{
  "PuntosInvitado__ApiKey": "***",
  "PuntosInvitado__BaseUrl": "https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging",
  "EtiquetasPromociones__BaseUrl": "https://ext-api.acity.com.pe/api-promociones-web"
}
```

## Orden de ejecución

| # | Qué | Owner | Estado |
|---|---|---|---|
| 1 | Commit docs + appsettings.Production.json | Jack | ✅ |
| 2 | `docker build` + sanity `/health` local | Jack | ✅ |
| 3 | ECR login + tag + push `:latest` | Jack | ✅ |
| 4 | Secret actualizado con VPCE URL + HostHeader + key válida | Jack | ✅ |
| 5 | `register-task-definition :8` + deploy `force-new-deployment` | Jack | ✅ |
| 6 | CloudWatch — app arranca sin `AccessDenied` | Jack | ✅ |
| 7 | Smoke: `/health` ✅ `/etiquetas/88` ✅ `/puntos/518356` ❌ 502 | Jack | ⚠️ |
| 8 | VPCE SG: inbound 443 desde `sg-0fb336c94b547cbec` | **Dany** | ⏳ |
| 9 | Re-smoke puntos tras SG fix | Jack | ⏳ |

> **Bloqueado en paso 8**: ECS SG `sg-0fb336c94b547cbec` no tiene acceso al VPCE endpoint. TLS se corta. Ver diagnóstico en test-plan.

## Notas PROD (bloqueado)

- Secret PROD: `secret-col-satelite-api_integracion-apikeys-prod` en `us-east-1` — pendiente URL + key de Maycol
- Task def PROD: misma env var con nombre PROD
- Upstream puntos es VPC-private: smoke tests siempre requieren VPN o estar en la VPC
