# Pase PROD v1.1.0 — WebSol Invitados

**2026-05-09 · Jack Aguilar** · imagen `1.0.3` → `1.1.1` · QA Oregon 11/11 PASS 2026-05-13

> ⚠️ `1.1.0` en ECR PROD es imagen anterior (sin soporte `x-api-key` ni logging). Usar `1.1.1`.

| Cambio | Detalle |
|---|---|
| `/api/websol/invitados/{id}/puntos` | NUEVO — proxy upstream. `startDate`/`endDate` opcionales, rango máx 31 días → 400 |
| `/api/websol/invitados/{id}/etiquetas` | existía — se activa via feature flag |

---

## Estado

- ✅ P1 secret cargado (corrección: `PuntosInvitado__BaseUrl` debe terminar en `/production` — ver P1)
- ✅ P2 API Gateway rutas agregadas + deploy stage
- ✅ P3 imagen `1.1.1` en ECR PROD (`sha256:2ee643bb...`) — misma imagen validada en QA 2026-05-13
- ⏳ **P4 pendiente Plataforma** — task def nueva con feature flags + `force-new-deployment` (recarga secret y activa endpoints)
- ⏳ P5 smoke test 11/11 después de P4

---

## P1 — Secret PROD (Jack)

Secret: `secret-col-satelite-api_integracion_prod` (us-east-1)

```bash
# Leer
aws secretsmanager get-secret-value --secret-id secret-col-satelite-api_integracion_prod \
  --region us-east-1 --profile JackAcity --query SecretString --output text
```

Fusionar al JSON existente:

```json
"EtiquetasPromociones__BaseUrl": "https://api-promociones-web.casinoatlanticcity.com/web",
"EtiquetasPromociones__ApiKey":  "<API_KEY_PROD_ETIQUETAS>",
"PuntosInvitado__BaseUrl":       "https://spugv4t1wf.execute-api.us-east-1.amazonaws.com/production",
"PuntosInvitado__ApiKey":        "LZkkIw6N5EgQosef3F8r3uty6l22M1L2u6UIwIdc"
```

⚠️ `EtiquetasPromociones__ApiKey` es obligatorio — startup lanza `InvalidOperationException` si está vacío.

```bash
# Actualizar
aws secretsmanager put-secret-value --secret-id secret-col-satelite-api_integracion_prod \
  --region us-east-1 --profile JackAcity --secret-string '<JSON_COMPLETO>'
```

⚠️ No doble backslash — editar via CLI, verificar `\RESET` sin duplicar.

---

## P2 — API Gateway (Plataforma)

ID: `904mdjq8nl` (Private, us-east-1)

| Recurso | Método | Integration | API Key Required |
|---|---|---|---|
| `/api/websol/invitados/{id}/etiquetas` | GET | HTTP Proxy → VPC Link `r21bz2` → ALB | ✅ |
| `/api/websol/invitados/{id}/puntos` | GET | HTTP Proxy → VPC Link `r21bz2` → ALB | ✅ |

URL integración: `http://internal-alb-col-satelite-api-integracion-1647453091.us-east-1.elb.amazonaws.com/{proxy}`

**Actions → Deploy API → Stage: production** ⚠️ Verificar API Key Required = true en Method Request de cada recurso.

---

## P3 — Build + Push ECR (Jack)

```bash
✅ DONE 2026-05-13 — imagen `1.1.1` (`sha256:2ee643bb...`) ya está en ECR PROD. No re-ejecutar.
```

---

## P4 — ECS Deploy (Plataforma)

```bash
aws ecs describe-task-definition --task-definition ecstskdef-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile> --query taskDefinition > taskdef-current.json
```

Editar `taskdef-current.json`:
1. Tag imagen: `1.0.3` → `1.1.1`
2. Agregar env vars:
```json
{ "name": "Features__EnableEtiquetasInvitado", "value": "true" },
{ "name": "Features__EnablePuntosInvitado",    "value": "true" }
```
3. Eliminar campos read-only: `revision`, `status`, `taskDefinitionArn`, `requiresAttributes`, `compatibilities`, `registeredAt`, `registeredBy`
4. Guardar `taskdef-new.json` UTF-8 sin BOM:
```powershell
[System.IO.File]::WriteAllText("taskdef-new.json", $json, [System.Text.UTF8Encoding]::new($false))
```

```bash
aws ecs register-task-definition --cli-input-json file://taskdef-new.json \
  --region us-east-1 --profile <plataforma-profile>

aws ecs update-service --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --task-definition ecstskdef-col-satelite-api_integracion:<NEW_REV> \
  --force-new-deployment --region us-east-1 --profile <plataforma-profile>

aws ecs wait services-stable --cluster ecscluster-col-satelite-api_integracion \
  --services ecsserv-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile>
```

---

## P5 — Smoke Test (Jack)

Postman: `docs/specs/deploy/equipo/postman-vpcendpoint-qa-prod-v1.1.0.json` → carpeta **PROD — us-east-1**

| # | Endpoint | Esperado |
|---|---|---|
| 1 | `/health` | 200 |
| 2 | `/health/ready` | 200 DB Connected |
| 3 | `/api/websol/ejecutivos-cartera` | 200 |
| 4 | `/api/reportes/loteria/acumulacion?idDetalle=1174` | 200 |
| 5 | `/api/reportes/sorteo/acumulacion?idDetalle=1150` | 200 |
| 6 | `/api/reportes/sorteo/resultado` | 200 |
| 7 | `/api/reportes/loteria/resultado` | 200 |
| 8 | `/api/websol/invitados/89461/etiquetas` | 200 |
| 9 | `/api/websol/invitados/89461/puntos` | 200 |
| 10 | `/api/websol/invitados/89461/puntos?startDate=2026-04-01&endDate=2026-05-01` | 200 |
| 11 | `/api/websol/invitados/89461/puntos?startDate=2026-01-01&endDate=2026-05-09` | 400 |

---

## Contingencia

| Síntoma | Causa | Acción |
|---|---|---|
| 8-11 → 403 | API GW sin rutas o sin API Key Required | Repetir P2, verificar stage deployment |
| 8-11 → 502 | Secret sin BaseUrl/ApiKey | Verificar P1, reiniciar task ECS |
| 1-7 → 500 | IAM/DB | Ver `06-contingencia.md` |
| Cualquier 500 post-deploy | Feature flag activo, secret incompleto | Rollback |

**Rollback:**
```bash
aws ecs update-service --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --task-definition ecstskdef-col-satelite-api_integracion:<REV_ANTERIOR> \
  --force-new-deployment --region us-east-1 --profile <plataforma-profile>
```
