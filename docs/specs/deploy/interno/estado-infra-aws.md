# Estado Deploy AWS — Col Satelites Integracion

**Fecha update:** 2026-05-07
**Responsable:** Jack Aguilar
**Branch:** hotfix/feature-flags-prod-disable

---

## Resumen

**PROD 2026-05-07 (imagen 1.0.3 desplegada — 500 pendiente IAM):** Imagen 1.0.3 pusheada a ECR PROD us-east-1. Feature flags `EnableEtiquetasInvitado=false`, `EnablePuntosInvitado=false` en `appsettings.Production.json` — invitados endpoints deshabilitados en PROD, solo reportes activos. Todos los endpoints de negocio devuelven 500. Root cause probable: task role `role-col-prod-ecs-satelites_api_integracion` sin `secretsmanager:GetSecretValue` sobre `secret-col-satelite-api_integracion_prod` (us-east-1). **Plataforma debe verificar y aplicar el permiso IAM.** Ver §7.

**Entrega QA 2026-04-30 (etiquetas-invitado):** Endpoint nuevo `GET /api/websol/invitados/{id}/etiquetas` desplegado a QA AWS Cloud. **8/8 endpoints PASS** (7 previos + nuevo etiquetas). Imagen rebuild + redeploy. Fix SSL upstream: `ext_api → ext-api` (cert wildcard `*.acity.com.pe` requiere LDH RFC 6125, underscore inválido). Postman v3 con 9 items + 17 examples.

**Fase 5 COMPLETADA (2026-04-29):** Deploy QA migrado de DemeterQA on-prem (`10.99.202.4\DEMETER_QA,1482`) a **QA AWS Cloud** (`172.32.2.152\RESET,1482`). Task def revision 5, mismo image, secret actualizado. 7/7 endpoints PASS post-GRANTs DBA.

**Histórico Fase 1-4 (2026-04-28):** Docker → ECR → ECS Fargate → API GW REST v1 + API Key + VPC Link v2 + Custom Domain.

---

## 1. Lo que esta LISTO

### 1.1 Imagen Docker

| Campo | Valor |
|-------|-------|
| Imagen local | `col-satelites-integration:latest` |
| ECR URI | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest` |
| Digest vigente | `sha256:190fdd86aa48542c63faca9f8cbe6495a8675980d4e9ba77ceba19b8bc8bb81a` (2026-04-30, fix `ext-api`) |
| Digest previo | `sha256:4b08cc66e4b6fb65efa18e668f8816d8243111d294d440e95c309fda44d2a30c` (2026-04-28) |
| Push fecha | 2026-04-30 11:44 -05:00 |
| Size | 382 MB |
| Runtime | aspnet:10.0, non-root (appuser), puerto 8080 |

### 1.2 Smoke Test QA Cloud — 8/8 PASS (2026-04-30)

Via API Gateway `https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production`:

| # | Endpoint | HTTP | Tiempo | Notas |
|---|----------|------|--------|-------|
| 1 | `/health` | 200 | 1.07s | Healthy |
| 2 | `/health/ready` | 200 | 0.64s | DB Connected, Providers Loaded |
| 3 | `/api/websol/ejecutivos-cartera` | 200 | 0.62s | 40 ejecutivos |
| 4 | `/api/reportes/loteria/acumulacion?idDetalle=1153` | 200 | 0.94s | data poblada |
| 5 | `/api/reportes/sorteo/acumulacion?idDetalle=1` | 200 | 0.67s | data vacía válida |
| 6 | `/api/reportes/sorteo/resultado` | 200 | 1.10s | ganadores |
| 7 | `/api/reportes/loteria/resultado` | 200 | 1.17s | ganadores |
| 8 | `/api/websol/invitados/0/etiquetas` | 200 | 0.73s | **NUEVO** — 730 bytes upstream data |

Edge cases validados: `id=-1 → 400`, `id=abc → 404`, sin API Key → `403`.

### 1.3 Base de Datos QA (post-Fase 5)

| Aspecto | Valor |
|---------|-------|
| Server | `172.32.2.152\RESET,1482` (QA AWS / AWS RESET / AWS PROMOCIONES) |
| Usuario | `app_api_prmoc_satelites` |
| DBs | `bd_promocion_ejecucion`, `bd_promocion_resultado` |
| Schema | `sch_colsat` (unificado) |
| SPs | 4 activos en codigo C# + 5 sin handler |
| GRANTs aplicados Fase 5 | EXECUTE `usp_listar_ejecutivos_cartera`, SELECT `cfg_proyeccion_etapa`, SELECT `trx_ganador`, SELECT `trx_resultado_ejecucion_segmento` + el último (DBA) |
| Secreto AWS | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` (mismo ARN, valor actualizado) |
| Servidor anterior | `10.99.202.4\DEMETER_QA,1482` — deprecated (rollback path mantenido en task rev 4) |

### 1.4 Documentacion

| Doc | Ubicacion |
|-----|-----------|
| Spec completa Docker+ECR | `docs/specs/deploy/archive/EXEC-2026-04-28-fase8-docker-ecr.md` |
| Guia rapida local | `docs/specs/deploy/equipo/postman-docker-local-v1.0.3.json` |
| Referencia Docker | `docs/specs/deploy/archive/REF-docker-api.md` |
| Plantilla AWS | `docs/specs/deploy/interno/plantilla-despliegue-aws.md` |
| Indice deploy | `docs/specs/deploy/README.md` |
| Script pipeline | `docs/specs/deploy/archive/EXEC-2026-04-28-fase8-build-push.ps1` |

---

## 2. Infra AWS existente

| Recurso | Nombre / ARN | Estado |
|---------|-------------|--------|
| ECR Repo | `ecr-col-satelite-api-integracion` | imagen `latest` pusheada 2026-04-28 |
| ECS Cluster | `ecs-col-satelite-cluster-api_integracion` | ACTIVE |
| ECS Service | `svc-col-satelite-api-integracion` | desired=1, **running=1**, steady state, taskDef rev 5 |
| Task Definition | `task-col-satelite-api_integracion:5` | rev 5 (Fase 5, secret apunta a QA AWS Cloud); rev 4 conservada para rollback |
| ALB | `alb-col-qa-sat-api-integracion` | ACTIVE, interno |
| ALB DNS | `internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com` | Solo accesible desde VPC |
| Target Group | `tg-col-qa-sat-integ-8080` | Puerto 8080, health `/health`, **target healthy** |
| IAM Role | `role-col-qa-ecs-satelites_api_integracion` | Execution + Task role (misma) |
| VPC | `vpc-006dcc870e1c3881a` | Subnets privadas |
| Secrets Manager | `secret-col-satelite-api-integracion` | **Apunta a QA AWS Cloud `172.32.2.152\RESET,1482`** (Fase 5, 2026-04-29) |
| API Gateway REST v1 | `2ngfmp3sye` | **ACTIVO** — stage `production`, 7/7 endpoints PASS |
| VPC Link v2 | `mzm6pg` | AVAILABLE — usado por REST v1 |
| CW Log Group API GW | `/aws/apigateway/2ngfmp3sye` | Activo |

---

## 3. Historial de problemas resueltos

### Rev 2 (original): Faltaban env vars DB
- Solo tenia `ASPNETCORE_URLS=http://+:80`, sin connection strings
- Container no podia conectar a DB → crash

### Rev 3: Puerto 80 Permission Denied
- Se agregaron env vars DB correctas
- Pero `ASPNETCORE_URLS=http://+:80` + non-root user (`appuser`) = `SocketException(13): Permission denied`
- Non-root no puede bindear puertos <1024 en Linux

### Rev 4 (actual): Todo correcto
- Puerto cambiado a 8080 (match Dockerfile)
- Se agrego `runtimePlatform: X86_64/LINUX`
- Nuevo Target Group `tg-col-qa-sat-integ-8080` (port TG es inmutable, se creo nuevo)
- Nuevo servicio `svc-col-satelite-api-integracion` (service loadBalancers es inmutable, se recreo)
- ALB listener actualizado al nuevo TG

### Leccion: BOM en UTF-8
`aws ecs register-task-definition --cli-input-json file://...` falla con "Invalid JSON" si archivo tiene BOM (byte order mark). PowerShell `Out-File -Encoding utf8` agrega BOM. Fix: usar `[System.Text.UTF8Encoding]::new($false)`.

---

## 4. Estado actual — servicio corriendo

### ECS

| Aspecto | Valor |
|---------|-------|
| Cluster | `ecs-col-satelite-cluster-api_integracion` |
| Service | `svc-col-satelite-api-integracion` |
| Task Def | `task-col-satelite-api_integracion:5` |
| Status | **ACTIVE, running=1, steady state** |
| Image | `ecr-col-satelite-api-integracion:latest` |
| Port | 8080 (container + host) |
| Platform | Fargate, X86_64, LINUX |
| Network | awsvpc, subnets privadas, IP publica disabled |

### Env vars en Task Def rev 4

```json
[
    { "name": "ASPNETCORE_URLS", "value": "http://+:8080" },
    { "name": "ASPNETCORE_ENVIRONMENT", "value": "Production" },
    { "name": "AWS_REGION", "value": "us-west-2" },
    { "name": "WebSol__Database__PromotionSecretName", "value": "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" },
    { "name": "WebSol__Database__PromotionResultadoSecretName", "value": "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" }
]
```

### CloudWatch Logs

```
Now listening on: http://[::]:8080
Application started.
Hosting environment: Production
GET /health → 200
```

Zero errores. Health checks pasando.

### Networking

| Componente | Estado |
|-----------|--------|
| ALB | `alb-col-qa-sat-api-integracion` — active |
| ALB DNS | `internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com` |
| Target Group | `tg-col-qa-sat-integ-8080` — **target healthy** (172.32.2.154:8080) |
| Listener | HTTP:80 → forward to TG 8080 |
| Security Group | `sg-0fb336c94b547cbec` |

### REST API v1 — ACTIVO (2026-04-28)

| Campo | Valor |
|-------|-------|
| REST API ID | `2ngfmp3sye` |
| Tipo | REST API Regional (`apigateway` v1) |
| Stage | `production` |
| VPC Link | `mzm6pg` (v2) → `integrationTarget` = ALB ARN |
| URL base QA | `https://2ngfmp3sye.execute-api.us-west-2.amazonaws.com/production` |
| API Key | `key-col-satelite-api-integracion` = `zE5bzul1Du70hty7ZlJVX15Sa3EJBBGh8YPco7Im` |
| Usage Plan | `usage-plan-col-satelite-api-integracion` (`tgl0be`) |
| Verificacion | 7/7 endpoints PASS + 403 sin key (2026-04-28) |

### Custom Domain QA — Creado, esperando DNS (2026-04-29)

| Campo | Valor |
|-------|-------|
| Domain name | `api-qa-col-satelite.acity.com.pe` |
| Status API GW | AVAILABLE |
| Endpoint type | REGIONAL |
| Security policy | TLS_1_2 (= TLS_2_0 consola Dany) ✓ |
| Cert ACM | `arn:aws:acm:us-west-2:426985588491:certificate/252a060f-8765-4e87-8e3a-060fd57213b8` (`*.acity.com.pe`) |
| Regional domain name (CNAME target) | `d-k1yba1h1uj.execute-api.us-west-2.amazonaws.com` |
| Regional hosted zone ID (ALIAS) | `Z2OJLYMUO9EFXC` |
| Base path mapping | raiz → `2ngfmp3sye` / `production` |
| URL final post-DNS | `https://api-qa-col-satelite.acity.com.pe` |
| **Pendiente DNS** | Ticket plataforma (CNAME en `acity.com.pe`), envio 2026-04-29 |

> URL `execute-api` original sigue activa intacta. QA puede seguir probando sin esperar DNS.

### HTTP API v2 — ELIMINADO (cleanup 2026-04-29)

`xu8ii0nrm3` eliminado. Reemplazado por REST API v1 `2ngfmp3sye` (estable, productivo).

> **Leccion critica conservada:** HTTP API con stage nombrado (`production`) NO stripea el stage del path → backend recibe `/production/health` → 404. Usar siempre stage `$default` para HTTP API con VPC Link a backends sin prefijo de stage. Por esto se migró a REST API v1 con stage `production` (que sí stripea el prefijo correctamente).

### Comandos de verificacion

```powershell
# Status servicio
aws ecs describe-services --cluster ecs-col-satelite-cluster-api_integracion --services svc-col-satelite-api-integracion --region us-west-2 --profile JackAcity --query "services[0].{status:status,running:runningCount,desired:desiredCount}"

# Target health
aws elbv2 describe-target-health --target-group-arn "arn:aws:elasticloadbalancing:us-west-2:426985588491:targetgroup/tg-col-qa-sat-integ-8080/76c3f15bd010b123" --region us-west-2 --profile JackAcity

# Logs
aws logs tail /ecs/task-col-satelite-api_integracion --follow --region us-west-2 --profile JackAcity

# Re-deploy (despues de push nueva imagen)
aws ecs update-service --cluster ecs-col-satelite-cluster-api_integracion --service svc-col-satelite-api-integracion --force-new-deployment --region us-west-2 --profile JackAcity
```

---

## 5. Cleanup AWS — COMPLETADO 2026-04-29

### Recursos eliminados (Path B abandonado + HTTP API v2 superseded)

| Recurso | ID / ARN | Estado | Eliminado por |
|---------|----------|--------|---------------|
| HTTP API v2 | `xu8ii0nrm3` | DELETED | Manual consola (Jack) |
| VPC Link v1 | `gqopjc` (FAILED) | DELETED | Manual consola (Jack) |
| NLB | `nlb-col-qa-sat-api-integracion` | DELETED | CLI |
| NLB Listener TCP:80 | (interno NLB) | auto-DELETED con NLB | CLI |
| NLB Target Group | `nlb-tg-col-qa-sat-integracion` | DELETED | CLI |

### Lecciones (Path B abandonado)

Bloqueante original (Path B = NLB + VPC Link v1):
```
"User does not have sufficient permissions to create VPC endpoint services"
```

Path A (vigente) = REST API v1 + VPC Link v2 (`mzm6pg`) + `integrationTarget=<ALB_ARN>`. Ver `analisis-vpclink-v2-rest-api.md`.

### Tooling — Resuelto 2026-04-28

Helpdesk hizo upgrade AWS CLI 2.27.50 → **2.34.38**. Campo `integrationTarget` ahora expuesto en CLI. Sin necesidad de boto3.
---

## 6. Alternativa rapida: QA prueba via Docker local

Si los pasos AWS toman tiempo, QA puede probar ahora con Docker en su maquina:

1. Instalar Docker Desktop
2. Pull imagen: `docker pull 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest`
3. Importar `docs/specs/deploy/equipo/postman-docker-local-v1.0.3.json` en Postman
4. Probar con carpeta QA (`localhost:8090`) o DEV (`localhost:8081`)

O si tiene AWS CLI configurado, usar Opcion 1 (AWS Secrets).

---

## 7. Notas para produccion

| Aspecto | Estado | Accion |
|---------|--------|--------|
| SPs en servidor producción | Pendiente Cafu | DBA ejecuta scripts `docs/scripts/cartera/aws-reset/` (mismo SQL CREATE) |
| GRANTs producción | Pendiente Cafu | DBA ejecuta GRANTs equivalentes a Fase 5 (EXECUTE SPs + SELECT tablas) |
| Secreto AWS con IP producción | Pendiente | `aws secretsmanager put-secret-value` con IP real producción |
| Cross-DB SP verificación | Pendiente | `usp_reporte_promociones_mixtas_resultado` hace queries cross-DB |
| Smoke test producción | ⚠️ Bloqueado | Bloqueado por 500 en todos endpoints — ver §8 |

---

## 8. Produccion — Estado 2026-05-07

### 7.1 ECR PROD

| Campo | Valor |
|-------|-------|
| Repositorio | `ecr-col-satelite-api_integracion` (us-east-1, naming ADR-006 — guión bajo) |
| URI | `426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion` |
| Imágenes presentes | `1.0.0`, `1.0.1`, `1.0.2`, `1.0.3`, `latest` |
| Imagen activa | `1.0.3` (2026-05-07) |
| Feature flags 1.0.3 | `EnableEtiquetasInvitado=false`, `EnablePuntosInvitado=false` — invitados endpoints no registrados |

### 7.2 API Gateway PROD

| Campo | Valor |
|-------|-------|
| REST API ID | `ibrumvudg9` |
| Tipo | REST API `PRIVATE` (solo accesible desde VPC via VPC endpoint) |
| Stage | `production` |
| URL base PROD | `https://ibrumvudg9.execute-api.us-east-1.amazonaws.com/production` |
| API Key | Provista por Plataforma (en `postman-vpcendpoint-qa-prod-v1.0.3.json`) |
| VPC Link | `x7wcsc` (V2, AVAILABLE, vpc-comunicaciones) |

### 7.3 Smoke test PROD — FALLA 500 (2026-05-07)

Via VPC endpoint PROD (`ibrumvudg9.execute-api.us-east-1.amazonaws.com/production`):

| # | Endpoint | HTTP | Estado |
|---|----------|------|--------|
| 1 | `/health` | 200 | OK — lazy loading, no necesita secret en startup |
| 2 | `/health/ready` | — | No probado aún |
| 3 | `/api/websol/ejecutivos-cartera` | 500 | Falla al leer secret |
| 4 | `/api/reportes/loteria/acumulacion?idDetalle=1174` | 500 | Falla al leer secret |
| 5 | `/api/reportes/sorteo/acumulacion?idDetalle=1174` | 500 | Falla al leer secret |
| 6 | `/api/reportes/sorteo/resultado` | 500 | Falla al leer secret |
| 7 | `/api/reportes/loteria/resultado` | 500 | Falla al leer secret |

### 7.4 Root cause — IAM task role sin permiso Secrets Manager

La app lee `secret-col-satelite-api_integracion_prod` en runtime (por request, lazy). Si el task role no tiene `secretsmanager:GetSecretValue` sobre ese ARN en us-east-1, el container arranca OK (health=200) pero falla en el primer endpoint que accede a DB.

**Evidencia:**
- Imagen verificada correcta: misma imagen pasa 7/7 localmente con credenciales AWS explícitas
- QA funciona porque su task role tiene el permiso sobre el secret de QA
- PROD task role identificado: `role-col-prod-ecs-satelites_api_integracion`

**Acción requerida Plataforma:**
```
IAM Role:   role-col-prod-ecs-satelites_api_integracion
Permiso:    secretsmanager:GetSecretValue
Recurso:    arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-*
Región:     us-east-1
```

Después de aplicar el permiso: `aws ecs update-service --force-new-deployment` para que el task lea el nuevo rol. Luego re-ejecutar smoke test con `postman-vpcendpoint-qa-prod-v1.0.3.json` (carpeta PROD).

### 7.5 Postman collections disponibles para verificación

| Collection | Scope | Dónde importar |
|-----------|-------|----------------|
| `postman-vpcendpoint-qa-prod-v1.0.3.json` | VPC endpoint QA + PROD (requiere VPN) | Postman → Import → File |
| `postman-docker-local-v1.0.3.json` | Docker local 5 containers (cualquiera con Docker) | Postman → Import → File |
