---
title: "Operaciones AWS — Referencia Interna Equipo Atlantic City"
subtitle: "Engineering deep-dive del servicio Col Satélites Integración"
audience: "Equipo interno Atlantic City — NO entregar a Plataforma"
author: "Jack Aguilar (jaaguilar@acity.com.pe)"
date: "2026-05-05"
version: "v1.0"
---

> **Audiencia:** este documento es referencia interna del equipo Atlantic City Casino. **NO** se entrega a Plataforma. El runbook que va a Plataforma es `runbook-plataforma-v3.md` (formato click-a-click, naming ADR-006). Aquí queda el contenido engineering: troubleshooting árbol de decisión, DR/RTO/RPO, lecciones aprendidas, glosario, checklist pre-pase, sequence diagrams, componentes lógicos.

# 1. Diagramas de soporte

| Diagrama | Path |
|---|---|
| Network topology QA | `docs/architecture/diagrams/deploy-internal/02-network.svg` |
| Componentes lógicos modular monolith | `docs/architecture/diagrams/deploy-internal/03-componentes.svg` |
| Sequence deploy pipeline | `docs/architecture/diagrams/deploy-internal/04-deploy-sequence.svg` |
| Sequence rollback | `docs/architecture/diagrams/deploy-internal/05-rollback-sequence.svg` |

# 2. Disaster Recovery — RTO / RPO

| Escenario | RTO objetivo | RPO | Procedimiento |
|---|---|---|---|
| Task crash individual | < 2 min | 0 | Fargate auto-restart (default ECS Service) |
| Bad deploy detectado | 15-30 min | 0 | Rollback runbook §5 |
| Single AZ failure | < 5 min | 0 | Fargate replace task en otra AZ (HA con 2 subnets) |
| Imagen ECR corrupta / borrada | 1-2 h | 0 | Rebuild from source (branch git) + push + redeploy |
| Region failure | N/A | N/A | Sin plan multi-region (decisión actual: revisar para Prod) |
| Secret comprometido | 30-60 min | 0 | Rotar secret + force-new-deployment (§5.1) |
| API Key filtrada | 5-15 min | 0 | Crear nueva key + asociar Usage Plan + invalidar antigua (§5.2) |
| DB caída | depende DBA | depende DBA | Coordinar Cafu — fuera de scope este servicio |

**Backups automáticos:**

- ECS task definition revisions: histórico ilimitado por default AWS
- ECR image digests: retenidos hasta lifecycle policy
- Secrets Manager versions: 100 versiones por default
- CloudWatch logs: retención `Never expire` por default (recomendado: 30 días QA, 90 días Prod)

# 3. Troubleshooting — runtime árbol de decisión

## 3.1 5xx spike detectado

```bash
aws logs tail /ecs/ecstskdef-col-satelite-api_integracion \
  --since 5m --region <region> --profile <profile>
```

| Patrón en logs | Causa probable | Siguiente paso |
|---|---|---|
| `SqlException` / `Timeout expired` | DB connectivity o SP performance | Validar `/health/ready`. Si `Disconnected` → revisar secret + SG. Si `Connected` pero timeout → escalar Cafu (DBA) |
| `HttpRequestException` upstream | `api-promociones-web` caído | Verificar upstream con Maycol. Endpoint afectado: solo `/etiquetas` |
| `OutOfMemoryException` / `OOMKilled` | Memory limit task def insuficiente | Subir `memory` task def. Re-register + update-service |
| `TaskCanceledException` masivo | Timeout API GW (29s default) | Revisar performance SP. Plataforma puede subir timeout API GW si root-cause es SP optimizable |
| Stack trace `.NET unhandled` recurrente | Bug en código | Capturar stack, escalar Jack — fix forward o rollback |

## 3.2 `/health/ready` devuelve `database: Disconnected`

| Causa | Solución |
|---|---|
| Secret value cambiado pero servicio no refrescó | Force new deployment (la app lee secret en startup, NO auto-refresh) |
| SG bloquea TCP outbound a DB | Agregar regla outbound TCP al CIDR de la DB |
| Password DB cambiado por DBA | Coordinar con Cafu, actualizar secret, force new deployment |
| DB caída | Escalar Cafu (DBA) |

## 3.3 Latencia alta (>3s p99 sostenido)

1. Verificar CloudWatch metric `TargetResponseTime` del Target Group
2. Si latencia ALB→ECS alta → revisar `aws ecs describe-services` event log + CPU del task
3. Si latencia ECS→DB alta → query plan SP con Cafu
4. Si latencia API GW→ALB alta → revisar VPC Link health

# 4. Errores comunes durante deploy

| Error | Causa | Solución |
|---|---|---|
| `SocketException(13): Permission denied` en startup container | Puerto <1024 con non-root user (`appuser`) | Usar puerto >= 1024 (8080 estándar). NO cambiar Dockerfile a root. |
| `Invalid JSON` al `aws ecs register-task-definition --cli-input-json` | Archivo JSON con BOM (PowerShell `Out-File -Encoding utf8`) | Guardar archivo con `[System.Text.UTF8Encoding]::new($false)` o editor que NO añada BOM |
| Backend recibe `/<stage>/health` → 404 | API Gateway HTTP API v2 con stage nombrado no stripea prefijo | Usar REST API v1 (stripea correctamente) |
| `User does not have sufficient permissions to create VPC endpoint services` | Path B (NLB + VPC Link v1) requiere permisos especiales | Usar Path A: REST API v1 + VPC Link v2 + `integrationTarget=<ALB_ARN>` |
| Cambio puerto Target Group falla | TG `port` es inmutable | Crear TG nuevo, actualizar listener ALB, eliminar TG viejo |
| Cambio puerto en `loadBalancers` del servicio falla | `service.loadBalancers.containerPort` es inmutable | Eliminar servicio, recrear con puerto correcto |
| API GW devuelve `403 Forbidden` con API Key correcta | Usage Plan no asociado al stage | Verificar `aws apigateway get-usage-plans` que stage está en `apiStages` |

# 5. Incident playbooks de seguridad

## 5.1 Filtración de credenciales DB (secret leak)

1. Coordinar con Cafu (DBA) — cambiar password en SQL Server
2. Actualizar secret en AWS:

```bash
aws secretsmanager put-secret-value \
  --secret-id <SECRET_ARN> \
  --secret-string file://secret-new.json \
  --region <region> --profile <profile>
```

3. Force new deployment ECS (la app lee secret en startup, NO refresca):

```bash
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --force-new-deployment \
  --region <region> --profile <profile>
```

4. Validar `/health/ready` → `database: Connected`
5. Eliminar archivo `secret-new.json` del filesystem
6. Documentar incidente

## 5.2 Filtración de API Key

```bash
# 1. Crear nueva API Key
NEW_KEY_ID=$(aws apigateway create-api-key \
  --name "apikey-col-satelite-api_integracion_prod-rotated-$(date +%Y%m%d)" \
  --enabled \
  --region <region> --profile <profile> \
  --query 'id' --output text)

# 2. Asociar al Usage Plan
aws apigateway create-usage-plan-key \
  --usage-plan-id <USAGE_PLAN_ID> \
  --key-id $NEW_KEY_ID \
  --key-type API_KEY \
  --region <region> --profile <profile>

# 3. Notificar consumidores con nueva key
# 4. Eliminar key vieja
aws apigateway delete-api-key \
  --api-key <OLD_KEY_ID> \
  --region <region> --profile <profile>
```

Política recomendada: rotación obligatoria cada 6 meses + tras cada incidente.

## 5.3 Imagen ECR comprometida

1. Identificar digest comprometido (`aws ecr describe-images`)
2. Tag-lo como `compromised-YYYYMMDD` (no eliminar — auditoría)
3. Build + push imagen limpia desde fuente
4. Force new deployment

## 5.4 Refresh del secret en runtime

Comportamiento actual: la app lee `WebSol__Database__PromotionSecretName` y `WebSol__Database__PromotionResultadoSecretName` UNA VEZ al startup. Cambios al secret NO se propagan automáticamente. Plataforma debe ejecutar `update-service --force-new-deployment` después de cada `put-secret-value`.

Recomendación futura: evaluar `IConfigurationRefresher` (.NET) para auto-refresh, o pasar a Secrets Manager rotation con Lambda rotation function.

# 6. CloudWatch Alarms recomendadas (10 alarmas)

| Alarma | Métrica | Threshold | Period | Acción |
|---|---|---|---|---|
| `ECS-CPU-High` | `AWS/ECS CPUUtilization` (Service) | > 80% | 5 min, 3 datapoints | SNS notify Jack + Plataforma |
| `ECS-Memory-High` | `AWS/ECS MemoryUtilization` (Service) | > 85% | 5 min, 3 datapoints | SNS notify |
| `ECS-Task-Count-Zero` | `RunningTaskCount` | < 1 | 1 min, 1 datapoint | **CRÍTICA** — page Jack |
| `ALB-Target-Unhealthy` | `AWS/ApplicationELB UnHealthyHostCount` | > 0 | 1 min, 2 datapoints | SNS notify |
| `ALB-5xx-Spike` | `HTTPCode_Target_5XX_Count` | > 5 | 1 min, 1 datapoint | SNS notify |
| `ALB-Latency-High` | `TargetResponseTime` p99 | > 3 sec | 5 min, 3 datapoints | SNS notify |
| `APIGW-5xx-Spike` | `AWS/ApiGateway 5XXError` (stage) | > 5 | 1 min, 1 datapoint | SNS notify |
| `APIGW-4xx-Anomaly` | `AWS/ApiGateway 4XXError` | > 50 | 5 min, 3 datapoints | SNS notify (anomaly hint API Key abuse) |
| `APIGW-Integration-Latency` | `IntegrationLatency` p99 | > 5 sec | 5 min | SNS notify |
| `Secrets-Access-Denied` | CloudTrail event filter `GetSecretValue AccessDenied` | > 0 | 1 min | **CRÍTICA** — page Jack |

SNS Topic recomendado: `sns-col-satelite-api_integracion_alarms` (PROD, ADR-006). Suscripciones: email `jaaguilar@acity.com.pe` + email Plataforma + opcional Slack/Teams webhook.

# 7. Auto-scaling y throttling

## 7.1 ECS Service auto-scaling (Prod)

```bash
aws application-autoscaling register-scalable-target \
  --service-namespace ecs \
  --resource-id service/ecscluster-col-satelite-api_integracion/ecsserv-col-satelite-api_integracion \
  --scalable-dimension ecs:service:DesiredCount \
  --min-capacity 2 --max-capacity 6 \
  --region <region> --profile <profile>
```

| Aspecto Prod | Recomendación |
|---|---|
| Min capacity | 2 (HA real) |
| Max capacity | 6 (revisar costo) |
| Métrica scaling | CPU 70% target tracking |
| Scale-in cooldown | 300 sec |
| Scale-out cooldown | 60 sec |

## 7.2 API Gateway Usage Plan throttling (Prod)

```bash
aws apigateway update-usage-plan \
  --usage-plan-id <USAGE_PLAN_ID> \
  --patch-operations \
    op=replace,path=/throttle/rateLimit,value=100 \
    op=replace,path=/throttle/burstLimit,value=200 \
    op=replace,path=/quota/limit,value=100000 \
    op=replace,path=/quota/period,value=DAY
```

# 8. Tags AWS — cost tracking y compliance

| Tag key | Valor QA | Valor Prod |
|---|---|---|
| `Environment` | `qa` | `production` |
| `Project` | `col-satelites-integracion` | `col-satelites-integracion` |
| `Owner` | `jack-aguilar` | `jack-aguilar` |
| `Team` | `colaboracion` | `colaboracion` |
| `CostCenter` | `<TBD finanzas>` | `<TBD>` |
| `ManagedBy` | `manual` | `terraform` (objetivo) |

Budget alert recomendado Prod: $200/mes con alarma a 80%.

# 9. Observabilidad — config recomendada

## 9.1 CloudWatch Logs retention

```bash
# QA: 30 días / Prod: 90 días
aws logs put-retention-policy \
  --log-group-name /ecs/ecstskdef-col-satelite-api_integracion \
  --retention-in-days 30 \
  --region <region> --profile <profile>
```

## 9.2 API Gateway access logs

Formato JSON estructurado obligatorio:

```json
{
  "requestId": "$context.requestId",
  "sourceIp": "$context.identity.sourceIp",
  "userAgent": "$context.identity.userAgent",
  "method": "$context.httpMethod",
  "path": "$context.path",
  "status": "$context.status",
  "latency": "$context.responseLatency",
  "integrationLatency": "$context.integrationLatency"
}
```

## 9.3 VPC Flow Logs

Recomendación: habilitar Flow Logs en VPC Prod para auditoría y forensics post-incidente. Costo bajo, beneficio alto.

## 9.4 AWS X-Ray

Estado: NO habilitado. Evaluar para Prod si latencia es problema. Requiere instrumentar la app (.NET SDK X-Ray) — implica cambios de código.

# 10. WAF y protección DDoS (Prod)

- AWS WAF con managed rule groups (`AWSManagedRulesCommonRuleSet`, `AWSManagedRulesKnownBadInputsRuleSet`)
- Rate-based rule (>2000 requests / 5 min por IP → block)
- Geo restriction si aplica (solo Perú / LATAM)
- IP allow-list para endpoints sensibles (`/api/websol/ejecutivos-cartera`)
- AWS Shield Standard incluido gratis. Advanced solo si DDoS comprobado.

# 11. Change management — permisos deploy QA vs Prod

| Acción | Quién la ejecuta | Cómo se aprueba |
|---|---|---|
| Deploy QA (push imagen + update service) | Jack (owner técnico) | Autoservicio, auto-aprobado |
| Crear/modificar recursos AWS QA | Jack | Autoservicio |
| Deploy Prod | Plataforma (con CR aprobado) | Ticket Plataforma + aprobación LT (Dany) |
| Crear/modificar recursos AWS Prod | Plataforma | Ticket Plataforma + aprobación LT |
| Rollback emergencia | Jack o Plataforma | Sin aprobación previa, post-mortem obligatorio |

# 12. Lecciones de proceso (post-mortem QA AWS)

1. **Validar técnicamente con throwaway** antes de tocar productivo (especialmente VPC Link, NLB).
2. **Comparar contra plantilla Dany** — desviaciones se justifican por escrito.
3. **CHECKPOINT humano** antes de cada creación AWS destructiva.
4. **AWS CLI flags estándar**: `--profile <profile> --region <region>` siempre.
5. **Naming reales** ≠ plantilla original — siempre verificar `aws describe-*` antes de asumir.
6. **No depender de `:latest`** para auditabilidad — registrar task def con digest `@sha256:` específico.
7. **DNS de custom domain depende de plataforma** — abrir ticket apenas se cree el custom domain en API GW.

# 13. Desviaciones respecto a plantilla Dany (QA actual)

## 13.1 CORS Allow-Origin = `*` (QA temporal)

| Aspecto | Plantilla Dany | QA actual |
|---|---|---|
| Allow-Headers | `*` | `*` ✓ |
| Allow-Origin | URLs reales frontend | `*` |

Razón: entorno QA, consumido solo por equipo QA interno. Sin frontend público.
Acción Prod: restringir Allow-Origin a URLs reales del frontend casino.

## 13.2 TLS_2_0 en custom domain

La política TLS solo es configurable a nivel de custom domain. El custom domain QA `api-qa-col-satelite.acity.com.pe` ya tiene `securityPolicy=TLS_1_2` (= `TLS_2_0` en consola UI). El endpoint `execute-api` default ya soporta TLS 1.2+ sin opción configurable a nivel de stage.

# 14. Checklist pre-pase a Producción

## 14.1 Infra AWS

- [ ] Servidor de DB Producción asignado por Plataforma
- [ ] Secret Producción creado con connection strings reales
- [ ] DBA ejecutó scripts CREATE en servidor Producción (`docs/scripts/cartera/aws-reset/`)
- [ ] DBA aplicó GRANTs equivalentes a Fase 5 (EXECUTE SPs + SELECT tablas)
- [ ] Cluster ECS Producción definido
- [ ] Service ECS Producción creado, apuntando a task def Producción (digest específico, no `:latest`)
- [ ] ALB Producción + Target Group puerto 8080 creados
- [ ] API Gateway REST Producción creado (REST v1, no HTTP v2)
- [ ] VPC Link v2 Producción creado
- [ ] API Key Producción + Usage Plan creados, asociados al stage
- [ ] Custom Domain Producción creado en ACM + API GW
- [ ] Registro NAME on-premise + CNAME proxied Cloudflare en `casinoatlanticcity.com` apuntando al regional domain del API GW Producción
- [ ] Política TLS_1_2 en custom domain Producción

## 14.2 Aplicación

- [ ] CORS Allow-Origin restringido a URLs reales del frontend casino (no `*`)
- [ ] Variable `ASPNETCORE_ENVIRONMENT=Production`
- [ ] Logging level review (no DEBUG en producción)
- [ ] Health check `/health/ready` valida DB Producción correctamente

## 14.3 Operaciones

- [ ] CloudWatch Alarms creadas (10 alarmas §6)
- [ ] Log retention policy definida
- [ ] Backup strategy: task def revisions retention, secret versions retention
- [ ] Auto-scaling rules (mínimo 2, máximo 6)
- [ ] Tags AWS para cost tracking
- [ ] Budget alert AWS

## 14.4 Seguridad

- [ ] IAM Role Producción con least-privilege (execution + task roles separados)
- [ ] API Key rotación documentada
- [ ] Secret rotación habilitada (Secrets Manager rotation feature)
- [ ] Audit log de quién puede update task def / update service Producción
- [ ] Revisión Security Group (solo puertos requeridos abiertos)

## 14.5 Documentación

- [ ] Runbook v3 Producción entregado a Plataforma (`docs/specs/deploy/runbook-plataforma-v3.md`)
- [ ] DRP (Disaster Recovery Plan): RTO/RPO confirmados §2
- [ ] Update `estado-deploy-aws.md` con sección Producción

## 14.6 Smoke / certificación

- [ ] Postman collection clonada para Producción (URL + API Key Prod)
- [ ] Smoke 8/8 endpoints PASS contra Producción
- [ ] Negativo `403` sin API Key validado en Producción
- [ ] Edge cases (id=-1, id=abc) validados en Producción

# 15. Glosario

| Término | Significado |
|---|---|
| ALB | Application Load Balancer (AWS) |
| TG | Target Group (asociado a ALB) |
| SG | Security Group (firewall AWS) |
| VPC | Virtual Private Cloud |
| VPC Link | Túnel privado de API Gateway hacia recursos en VPC |
| ACM | AWS Certificate Manager |
| ECR | Elastic Container Registry |
| ECS | Elastic Container Service |
| API GW | Amazon API Gateway |
| SP | Stored Procedure (SQL Server) |
| ETL | Extract Transform Load |
| RTO | Recovery Time Objective |
| RPO | Recovery Point Objective |
| CWL | CloudWatch Logs |
| DBA | Database Administrator |
| LT | Líder Técnico |
| SE | Software Engineer |
| `:latest` | Tag mutable de ECR (se sobrescribe en cada push) |
| `@sha256:` | Digest inmutable de imagen (recomendado para auditoría) |
| Path A | REST API v1 + VPC Link v2 (decisión vigente) |
| Path B | NLB + VPC Link v1 (abandonado — falta de permisos VPC endpoint services) |

# 16. Pendientes operativos resumidos

| Pendiente | Prioridad | Owner | Aplica a |
|---|---|---|---|
| Crear 10 alarmas CloudWatch + SNS topic | Alta | Plataforma | QA + Prod |
| Separar execution role de task role | Media | Plataforma | Prod |
| Habilitar log retention policy | Alta | Plataforma | QA + Prod |
| Aplicar tags AWS consistentes | Alta | Plataforma | QA + Prod |
| Configurar throttling Usage Plan | Media | Plataforma | Prod |
| Configurar auto-scaling ECS | Media | Plataforma | Prod |
| Habilitar VPC Flow Logs | Baja | Plataforma | QA + Prod |
| Habilitar ECR image scanning | Media | Plataforma | QA + Prod |
| Asociar AWS WAF | Media | Plataforma | Prod |
| Documentar usuarios con permisos deploy | Alta | Jack + Dany | QA + Prod |
| Restringir CORS Allow-Origin | Alta | Jack (código) | Prod |
| Pasar a image tag inmutable + digest pinning | Media | Jack (proceso) | Prod |
| Habilitar Secrets Manager rotation | Media | Plataforma + Cafu | Prod |
| Crear Budget alert AWS | Media | Plataforma | Prod |

---

**Fin documento interno. NO entregar a Plataforma.**
