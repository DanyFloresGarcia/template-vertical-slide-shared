# 04 — CloudWatch

[← 03 API Gateway](03-api-gateway.md) · [→ 05 Deploy Procedure](05-deploy-procedure.md)

---

## Log Groups

‼️ **IMPORTANTE:** Nombramiento a confirmar con Plataforma (Angelo).

1. CloudWatch → Log groups → Create:

| Campo | Valor |
|---|---|
| Log group name | `/ecs/ecstskdef-col-satelite-api_integracion` |
| Retention setting | 90 días |

2. Repetir para API Gateway access logs:

| Campo | Valor |
|---|---|
| Log group name | `/aws/apigateway/apigw-col-satelite-api_integracion` |
| Retention setting | 90 días |

---

## Alarmas mínimas (go-live)

Configurar SNS topic `sns-col-satelite-api_integracion_alarms` con suscripción email `jaaguilar@acity.com.pe`.

| Alarma | Métrica | Threshold | Acción |
|---|---|---|---|
| `ECS-Task-Count-Zero` | `RunningTaskCount` < 1 | 1 min | **CRÍTICA** — page Jack |
| `ALB-5xx-Spike` | `HTTPCode_Target_5XX_Count` > 5 | 1 min | SNS notify |
| `APIGW-5xx-Spike` | `5XXError` > 5 | 1 min | SNS notify |

CloudWatch → Alarms → Create alarm para cada métrica.

‼️ **IMPORTANTE:** Las 3 alarmas son mínimo go-live. El set completo de 10 (CPU/memoria, latencias, throttling, anomalías 4xx, secret access denied) se configura post-pase desde el documento interno del equipo Atlantic City.
