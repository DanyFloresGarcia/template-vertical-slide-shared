# Análisis: ¿VPC Link v2 (`mzm6pg`) sirve para REST API v1?

**Fecha original:** 2026-04-28 19:20 -05
**Última actualización:** 2026-04-29 (cleanup completado)
**Responsable:** Jack Aguilar
**Branch:** feature/report-millioncity
**Trigger:** Permiso IAM faltante para crear VPC Link v1 → consola AWS sugiere usar VPC Link v2

> **Estado final:** Path A vigente (REST API v1 + VPC Link v2). Path B abandonado y recursos eliminados 2026-04-29.

---

## Estado actual (snapshot — post cleanup 2026-04-29)

### Recursos productivos (vigentes)

| Recurso | ID | Estado | Uso |
|---------|-----|--------|-----|
| REST API v1 | `2ngfmp3sye` | ACTIVE | Productivo QA, 7/7 PASS, stage `production` |
| VPC Link v2 | `mzm6pg` | AVAILABLE | Conecta REST API v1 → ALB |
| ALB | `alb-col-qa-sat-api-integracion` | ACTIVE | — |
| TG 8080 | `tg-col-qa-sat-integ-8080` | healthy | — |
| ECS svc | `svc-col-satelite-api-integracion` | running=1, taskDef rev 5 | — |

### Recursos eliminados 2026-04-29 (Path B abandonado + HTTP API v2 superseded)

| Recurso | ID/ARN | Estado final |
|---------|--------|--------------|
| HTTP API v2 | `xu8ii0nrm3` | DELETED |
| NLB TG | `nlb-tg-col-qa-sat-integracion` | DELETED |
| NLB | `nlb-col-qa-sat-api-integracion` | DELETED |
| NLB Listener | TCP:80 | DELETED (auto con NLB) |
| VPC Link v1 | `gqopjc` (FAILED) | DELETED |

---

## Pregunta crítica — RESUELTA ✓

**¿REST API v1 puede usar VPC Link v2 (`mzm6pg`)?** **SÍ, con campo `integrationTarget`.**

### Validación técnica (2026-04-28 19:50)

| Paso | Resultado |
|------|-----------|
| `create-rest-api` (REGIONAL) | OK |
| `put-method ANY` en root | OK |
| `put-integration` con `connectionId=mzm6pg` sin `integrationTarget` | FAIL: `IntegrationTarget is required for VpcLinkV2 mzm6pg` |
| `put-integration` con `integrationTarget=<ALB_DNS>` | FAIL: `is not a valid ALB or NLB arn` |
| `put-integration` con `integrationTarget=<ALB_ARN>` | **PASS ✓** |

### Hallazgos clave

| Hallazgo | Detalle |
|----------|---------|
| Campo nuevo requerido | `integrationTarget` |
| Valor del campo | ARN completo del ALB (NO DNS, NO nombre) |
| `connectionId` | `mzm6pg` (VPC Link v2 existente) |
| `connectionType` | `VPC_LINK` |
| AWS CLI 2.27.50 | NO expone `integrationTarget` (skeleton no lo lista) |
| boto3 1.42.97 | SÍ expone `integrationTarget` |
| AWS API server | Acepta y valida feature |

### Bloqueador tooling — RESUELTO ✓

AWS CLI 2.27.50 no exponia el campo. Helpdesk hizo upgrade a **AWS CLI 2.34.38** (2026-04-28). Skeleton ahora muestra `integrationTarget`. Implementacion via AWS CLI directo, sin necesidad de boto3.

| Tool | Version | `integrationTarget` |
|------|---------|---------------------|
| AWS CLI (anterior) | 2.27.50 | NO expuesto |
| AWS CLI (actual) | 2.34.38 | SI expuesto ✓ |
| boto3 (fallback) | 1.42.97 | SI expuesto ✓ |

### Script de validación

`scripts/deploy/test_vpclink_v2_rest.py` — throwaway autocontenida que crea REST API minimal, prueba `put-integration`, y elimina recurso al final.

---

## Paths evaluados

### Path A — REST API v1 + VPC Link v2 (`mzm6pg`)

**Topología:**
```
Cliente → REST API v1 (production stage + API Key)
       → VPC Link v2 mzm6pg
       → ALB interno → TG 8080 → ECS
```

URI integración: `http://internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com/{proxy}`

| Pros | Cons |
|------|------|
| Cero permisos IAM extra | Desviación menor del patrón Dany (v2 no v1) |
| Cero NLB → ahorro $16/mes | Requiere validación experimental |
| Continúa HOY | Requiere OK Dany (consultar) |
| Menos infra |  |
| Reutiliza `mzm6pg` ya validado |  |

### Path B — REST API v1 + VPC Link v1 (NLB) [plan original]

**Topología:**
```
Cliente → REST API v1
       → VPC Link v1 (nuevo, vía NLB)
       → NLB → ALB → TG 8080 → ECS
```

| Pros | Cons |
|------|------|
| Patrón Dany al 100% | Bloqueado por permisos IAM |
| NLB ya creado | Espera plataforma (mañana) |
|  | $16/mes extra |
|  | Más infra que mantener |

### Path C — Mantener HTTP API v2 actual

Descartado: Dany ya rechazó este patrón.

---

## Decisión final: PATH A (2026-04-28 19:55)

REST API v1 + Stage `production` + API Key + Usage Plan + VPC Link v2 (`mzm6pg`) + ALB ARN como `integrationTarget`. Sin NLB. Sin permisos IAM extra.

### Topología confirmada

```
Cliente → REST API v1 (production stage + API Key)
       → connectionType=VPC_LINK
       → connectionId=mzm6pg (VPC Link v2)
       → integrationTarget=<ALB_ARN>
       → ALB interno → TG 8080 → ECS Fargate
```

### Implementación: usar boto3, NO AWS CLI

Todos los `put-integration` deben hacerse via Python boto3 hasta que helpdesk actualice AWS CLI. Resto de comandos AWS CLI funcionan normal.

### Recursos a eliminar (creados hoy en intento Path B fallido)

Pendiente de validar inutilidad antes de eliminar:

| Recurso | ID/ARN |
|---------|--------|
| VPC Link v1 FAILED | `gqopjc` |
| NLB Listener TCP:80 | `arn:.../listener/.../6c12ab0a959b369b` |
| NLB | `arn:.../net/nlb-col-qa-sat-api-integracion/7f1a41db1520cc36` |
| NLB Target Group | `arn:.../targetgroup/nlb-tg-col-qa-sat-integracion/eab79f1d5b8ea990` |

**NO eliminar hasta:** REST API v1 desplegada + 7/7 endpoints PASS + verificación que ningún recurso productivo usa NLB/VPC Link v1.

---

## Decisión propuesta (histórico)

**Doble validación antes de cualquier acción destructiva:**

### Validación 1: Técnica (sin pedir nada)

Crear REST API "throwaway" minimal:
1. `aws apigateway create-rest-api --name test-vpclink-v2-compat`
2. `put-method` en root, ANY, no API key
3. `put-integration` con `connection-type=VPC_LINK --connection-id mzm6pg --uri http://<ALB_DNS>/health`
4. Si AWS acepta sin error → Path A viable
5. Si rechaza con error claro → Path B obligatorio
6. **Eliminar REST API de prueba inmediatamente**

Costo: $0, tiempo: ~5 min, riesgo: nulo (no toca productivo).

### Validación 2: Negocio (consultar Dany)

Mensaje:
> Dany, AWS console permite usar VPC Link v2 con REST API v1 directo (sin NLB). Esto evita:
> - Crear NLB nuevo ($16/mes)
> - Solicitar permisos IAM extra
>
> ¿Aceptas REST API v1 + Stage `production` + API Key + Usage Plan + VPC Link v2 (`mzm6pg` existente)? Cumple todos tus lineamientos excepto la implementación de VPC Link.

### Si AMBAS validaciones OK → Path A

1. Crear REST API real (Fase 2 plan original) con `connection-id=mzm6pg`
2. URI: ALB DNS (`internal-alb-...`) en lugar de NLB DNS
3. Verificar 7/7 endpoints
4. **DESPUÉS** del 7/7 PASS:
   - Eliminar `gqopjc` (VPC Link v1 FAILED)
   - Eliminar NLB Listener, NLB, NLB TG (creados hoy, sin uso)
   - Eliminar HTTP API v2 `xu8ii0nrm3` (cleanup original)
   - Mantener `mzm6pg`

### Si Path A bloqueado → Path B

1. Mantener NLB tal como está
2. Eliminar `gqopjc` FAILED
3. Esperar permisos IAM mañana
4. Reanudar plan original Paso 5+

---

## Comandos de validación 1 (no destructivos)

```bash
# 1. Crear REST API de prueba
aws apigateway create-rest-api \
  --name test-vpclink-v2-compat-DELETE-ME \
  --endpoint-configuration types=REGIONAL \
  --profile JackAcity --region us-west-2

# Anotar <TEST_API_ID>

# 2. Obtener root resource id
aws apigateway get-resources --rest-api-id <TEST_API_ID> \
  --query "items[?path=='/'].id" --output text \
  --profile JackAcity --region us-west-2

# 3. put-method
MSYS_NO_PATHCONV=1 aws apigateway put-method \
  --rest-api-id <TEST_API_ID> \
  --resource-id <ROOT_ID> \
  --http-method ANY \
  --authorization-type NONE \
  --profile JackAcity --region us-west-2

# 4. put-integration con VPC Link v2 mzm6pg ← LA PRUEBA
MSYS_NO_PATHCONV=1 aws apigateway put-integration \
  --rest-api-id <TEST_API_ID> \
  --resource-id <ROOT_ID> \
  --http-method ANY \
  --type HTTP_PROXY \
  --integration-http-method GET \
  --uri "http://internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com/health" \
  --connection-type VPC_LINK \
  --connection-id mzm6pg \
  --profile JackAcity --region us-west-2

# Si Paso 4 retorna integración OK → Path A viable
# Si Paso 4 retorna error → leer mensaje, decidir

# 5. (opcional) deploy + curl para test end-to-end
# 6. CLEANUP obligatorio
aws apigateway delete-rest-api --rest-api-id <TEST_API_ID> \
  --profile JackAcity --region us-west-2
```

---

## Riesgos y mitigaciones

| Riesgo | Probabilidad | Impacto | Mitigación |
|--------|-------------|---------|-----------|
| `put-integration` rechaza mzm6pg con REST API | Media | Bajo (test es throwaway) | Fallback Path B |
| AWS acepta integración pero falla en runtime | Baja | Medio | Probar `/health` end-to-end antes de borrar NLB |
| Dany rechaza Path A | Media | Bajo | Consultar antes; si rechaza, Path B |
| Eliminar NLB y luego necesitarlo | Baja | Bajo | NO eliminar NLB hasta 7/7 PASS en REST API |
| HTTP API v2 cae mientras migramos | Muy baja | Alto | Mantener `xu8ii0nrm3` activo hasta REST API verificada |

---

## Checklist de ejecución (próxima sesión)

- [ ] Mensaje a Dany consultando Path A
- [ ] Validación técnica: crear REST API throwaway, put-integration con mzm6pg
- [ ] Documentar resultado validación
- [ ] Si Path A: continuar Fase 2 con `mzm6pg` + ALB DNS
- [ ] Si Path B: esperar permisos IAM, mantener NLB
- [ ] NO eliminar recursos hoy hasta confirmar path
- [ ] Actualizar `estado-deploy-aws.md` con decisión final
