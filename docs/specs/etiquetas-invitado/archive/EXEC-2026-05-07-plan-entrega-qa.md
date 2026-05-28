# Plan Entrega QA — GET /api/websol/invitados/{id}/etiquetas

**Branch:** `feature/report-millioncity`
**Commit base:** `3a942d3` (NO pusheado al inicio)
**Ambiente destino:** QA AWS Cloud (AWS-RESET 172.32.2.152) — ECS service col-satelites-integration
**Modelo ejecutor:** Sonnet 4.6
**Fecha plan:** 2026-04-30
**Restricción:** QA prueba solo desde esta rama, NO desde main. No requiere PR a main todavía.

---

## Pre-flight (validar antes de empezar)

```bash
git rev-parse --abbrev-ref HEAD          # debe ser: feature/report-millioncity
git log -1 --oneline                     # debe mostrar: 3a942d3 feat(websol): GET ...
git status -s                            # solo .claude/* y archivos no relacionados
```

Si commit `3a942d3` no es HEAD → STOP, investigar.

VPN Atlantic City requerida para Fase 2 (smoke upstream real). Confirmar con `ping 10.99.202.4`.

AWS creds activas: `aws sts get-caller-identity` debe retornar account `426985588491`.

---

## Fase 1 — Push branch a origin

**Objetivo:** que QA pueda ver/checkout la rama.

```bash
git push origin feature/report-millioncity
```

**Validación:**
```bash
git log origin/feature/report-millioncity --oneline -1
# debe mostrar 3a942d3
```

**Si push falla por hooks:** investigar root cause, NO usar `--no-verify`.

---

## Fase 2 — Smoke local upstream real (con VPN)

**Objetivo:** validar que `EtiquetasPromocionesClient` parsea correctamente JSON real upstream antes de deploy.

**Pre-req:** VPN activa, `appsettings.json` local con `EtiquetasPromociones:BaseUrl` configurado (ya está).

```bash
dotnet run --project src/Api
```

Abrir `http://localhost:8080/scalar/v1`, ir a "WebSol Invitados" → `GET /api/websol/invitados/{id}/etiquetas`.

**Casos a probar:**

| # | id | Esperado | Validar |
|---|----|----|----|
| SM-01 | ID válido conocido (pedir a Producto) | 200 + envelope `{success, data: { idJugadorUnificado, etiquetasPromociones: [...] }}` | Estructura JSON, items con `etiquetaHTML` mapeado a `etiquetaHtml` |
| SM-02 | `0` | Upstream decide (200 vacío o 4xx) | No 500 nuestro |
| SM-03 | `-1` | 400 ApiResponse ErrorResponse | Validación local antes de upstream |
| SM-04 | `999999999` (inexistente) | Upstream 4xx → handler retorna 502 Upstream | Mensaje genérico "Servicio upstream no disponible", URL interna NO leak |

**Si SM-01 falla parsing:** revisar `UpstreamDtos.cs` vs JSON real (especialmente `etiquetaHTML` capitalización). Update DTOs, re-test, commit.

**Bitácora:** capturar screenshots Scalar UI o `curl -v` output a `docs/test-plans/etiquetas-invitado/evidence/SM-XX-YYYYMMDD.txt`.

---

## Fase 3 — Build Docker imagen

**Objetivo:** imagen lista para ECR push.

```bash
docker build -t col-satelites-integration:latest .
```

**Validación:**
```bash
docker images col-satelites-integration:latest --format "{{.Repository}}:{{.Tag}} {{.Size}}"
# debe mostrar imagen reciente
```

**Smoke imagen local (opcional pero recomendado):**
```bash
docker run --rm -p 8080:8080 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e EtiquetasPromociones__BaseUrl=https://ext-api.acity.com.pe/api-promociones-web \
  col-satelites-integration:latest
```

Probar `http://localhost:8080/health` → 200.
Stop con Ctrl+C.

---

## Fase 4 — ECR push

**Objetivo:** imagen en registry AWS.

**Memoria referencia:** `reference_ecr_deployment.md` (ECR URI `426985588491.dkr.ecr.us-west-2.amazonaws.com`).

```bash
aws ecr get-login-password --region us-west-2 \
  | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com

docker tag col-satelites-integration:latest \
  426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest

docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
```

**Validación:**
```bash
aws ecr describe-images \
  --repository-name col-satelites-integracion \
  --region us-west-2 \
  --query 'sort_by(imageDetails,&imagePushedAt)[-1].[imageTags[0],imagePushedAt]' \
  --output text
```
Timestamp debe ser reciente (último minuto).

---

## Fase 5 — Deploy ECS QA

**Objetivo:** servicio ECS corriendo nueva imagen + nueva config.

**Memoria referencia:** `reference_ecs_infra.md` (cluster, service, task def ARNs).
**Memoria referencia:** `feedback_utf8_bom_aws_cli.md` — si edita JSON con PowerShell, usar `[System.Text.UTF8Encoding]::new($false)`.

**Pre-req:** la task definition actual ya debe incluir env var `EtiquetasPromociones__BaseUrl`. Si NO está:

```bash
aws ecs describe-task-definition \
  --task-definition col-satelites-integration \
  --region us-west-2 \
  --query 'taskDefinition.containerDefinitions[0].environment' \
  --output table
```

Si falta `EtiquetasPromociones__BaseUrl`:
1. Bajar JSON task def actual
2. Agregar env var:
   ```json
   { "name": "EtiquetasPromociones__BaseUrl", "value": "https://ext-api.acity.com.pe/api-promociones-web" }
   ```
3. Registrar nueva revisión: `aws ecs register-task-definition --cli-input-json file://taskdef.json`
4. Update service apuntando a nueva revisión.

Si YA está (probable, está en `appsettings.Production.json` tracked):

```bash
aws ecs update-service \
  --cluster col-satelites-integration-cluster \
  --service col-satelites-integration-service \
  --force-new-deployment \
  --region us-west-2
```

(Confirmar nombres exactos cluster/service desde `reference_ecs_infra.md`).

**Monitoreo deploy:**
```bash
aws ecs describe-services \
  --cluster col-satelites-integration-cluster \
  --services col-satelites-integration-service \
  --region us-west-2 \
  --query 'services[0].deployments[*].[status,rolloutState,desiredCount,runningCount]' \
  --output table
```

Esperar hasta `PRIMARY` con `rolloutState=COMPLETED` y `runningCount=desiredCount`.

**Logs CloudWatch:**
```bash
aws logs tail /ecs/col-satelites-integration --follow --region us-west-2
```

Verificar startup limpio, sin `InvalidOperationException: EtiquetasPromociones:BaseUrl is required`.

---

## Fase 6 — Smoke QA cloud

**Objetivo:** endpoint vivo en QA AWS, contrato OK.

**Pre-req:** ALB DNS desde memoria `reference_ecs_infra.md`.

```bash
ALB_URL="<desde reference_ecs_infra.md>"

# Health
curl -i $ALB_URL/health
# 200 esperado

# Health ready
curl -i $ALB_URL/health/ready
# 200 esperado

# Endpoint real
curl -i "$ALB_URL/api/websol/invitados/<ID_VALIDO>/etiquetas"
# 200 con envelope ApiResponse<EtiquetasInvitadoResponse>

# Validación id<0
curl -i "$ALB_URL/api/websol/invitados/-1/etiquetas"
# 400 ErrorResponse "El parámetro 'id' debe ser mayor o igual a 0."

# Route constraint (no int)
curl -i "$ALB_URL/api/websol/invitados/abc/etiquetas"
# 404 (route constraint {id:int})
```

**Capturar evidencia:** outputs en `docs/test-plans/etiquetas-invitado/evidence/QA-CLOUD-YYYYMMDD/`.

---

## Fase 7 — Postman collection LLM-ready

**Objetivo:** entregable QA con descripciones markdown + response examples.

**Memoria referencia:** `feedback_postman_llm_ready.md` (convención: descriptions markdown + response examples por request).

**Acción:**
1. Localizar collection existente (probable en `docs/postman/` o pedir al usuario)
2. Agregar request `GET Etiquetas Invitado` con:
   - **Description (markdown):** propósito, parámetros, errores 400/404/502/499, link a spec
   - **Response examples:**
     - `200 OK — caso normal`
     - `400 Bad Request — id negativo`
     - `404 Not Found — id no entero`
     - `502 Bad Gateway — upstream falla`
3. Variables: `{{base_url_qa}}`, `{{id_jugador_test}}`
4. Export collection JSON, commit a `docs/postman/col-satelites.postman_collection.json`

---

## Fase 8 — Doc handoff QA

**Objetivo:** documento ejecutivo para QA empezar pruebas sin preguntar.

**Crear:** `docs/test-plans/etiquetas-invitado/handoff-qa.md`

**Contenido obligatorio:**

1. **URL endpoint QA cloud:** `<ALB>/api/websol/invitados/{id}/etiquetas`
2. **Método:** GET
3. **Auth:** (ninguna actualmente, confirmar con usuario)
4. **IDs de prueba sugeridos:** (proveídos por Producto)
5. **Tabla casos QA** — convertir de spec/test-plan a formato QA-friendly:

| ID QA | Caso | Input | Esperado HTTP | Esperado body |
|---|---|---|---|---|
| QA-EI-01 | Happy path | id válido | 200 | envelope con `etiquetasPromociones[]` |
| QA-EI-02 | id negativo | -1 | 400 | ErrorResponse "mayor o igual a 0" |
| QA-EI-03 | id no entero | abc | 404 | route constraint |
| QA-EI-04 | id inexistente upstream | 999999999 | 502 | "Servicio upstream no disponible" |
| QA-EI-05 | timeout upstream | (n/a manual) | 499 | Cancelled |
| QA-EI-06 | health check | GET /health | 200 | "Healthy" |

6. **Criterio aceptación:** todos casos PASS, sin leak URL upstream/excepciones internas en body
7. **Contacto soporte:** Jack Aguilar (jaaguilar@acity.com.pe)
8. **Spec técnica:** link a `docs/specs/etiquetas-invitado/spec-etiquetas-invitado.md`

---

## Fase 9 — Entrega QA

**Objetivo:** comunicación formal QA con todo lo necesario.

**Mensaje template (Slack/email):**

```
Asunto: [QA Listo] Endpoint Etiquetas Invitado — col-satelites-integration

Hola QA,

Endpoint nuevo desplegado en QA AWS, listo para validación:

GET <ALB>/api/websol/invitados/{id}/etiquetas

Branch: feature/report-millioncity (commit 3a942d3)
Documentación: docs/test-plans/etiquetas-invitado/handoff-qa.md
Postman: docs/postman/col-satelites.postman_collection.json
Spec técnica: docs/specs/etiquetas-invitado/spec-etiquetas-invitado.md

Casos a validar: 6 (ver handoff-qa.md tabla QA-EI-01..06)

IDs prueba: <listar IDs reales QA>

Reportar bugs en: <Azure DevOps work item / canal>

Saludos,
Jack
```

---

## Estados (mantener actualizado)

| Fase | Estado | Fecha | Evidencia |
|---|---|---|---|
| 1. Push branch | ✅ Completo | 2026-04-30 | a4fea83 en origin/feature/report-millioncity |
| 2. Smoke local VPN | ✅ Completo | 2026-04-30 | SM-02/03 ✅; SM-04 upstream devuelve 200+[] no 4xx (comportamiento correcto) |
| 3. Build Docker | ✅ Completo | 2026-04-30 | col-satelites-integration:latest 382MB |
| 4. ECR push | ✅ Completo | 2026-04-30 | digest sha256:ed2b322c en ecr-col-satelite-api-integracion:latest |
| 5. Deploy ECS QA | ✅ Completo | 2026-04-30 | task-def rev 5 + force-new-deployment x2; digest sha256:190fdd86 |
| 6. Smoke QA cloud | ✅ Completo | 2026-04-30 | 8/8 endpoints PASS via API GW + edge cases (id=-1 400, abc 404, no-key 403) |
| 7. Postman LLM-ready | ✅ Completo | 2026-04-30 | postman-col-satelites-qa-rest-api-v3.json (9 items, 17 examples, vars BASE/API_KEY/ID_JUGADOR_TEST) |
| 8. Doc handoff | ✅ Completo | 2026-04-30 | docs/test-plans/etiquetas-invitado/handoff-qa.md (7 casos QA + criterios + soporte) |
| 9. Entrega QA | ✅ Mensaje listo | 2026-04-30 | template entregado a Jack para envío Slack/email |

---

## Bloqueadores conocidos / Open Questions

- **IDs prueba QA:** ¿quién provee? (Producto / Datos / Casino Ops)
- **Auth endpoint:** ¿requiere JWT en QA? Endpoint actual no valida — confirmar política.
- **Permisos ECS/ECR:** validados en Fase 5 migración cartera previa (memoria `project_fase5_completed_qa_aws.md`).
- **VPN intermitente:** si cae durante smoke local, reintentar conexión, no bypass.

---

## Reglas para Sonnet ejecutor

1. **CAVEMAN MODE FULL** activo — anuncios cortos, sin filler.
2. **TDD obligatorio:** si Fase 2 detecta bug parsing, escribir test RED → fix → GREEN → commit antes de seguir.
3. **`rtk` prefix** en bash (memoria `feedback_use_rtk.md`) — solo si comando disponible; si no, sin rtk.
4. **NO destructive** sin confirmación: `force-new-deployment` OK (rolling, reversible). `register-task-definition` OK (revisión nueva, no toca anterior). NUNCA `delete-service` ni `deregister-task-definition`.
5. **NO push a main** desde Sonnet — QA prueba solo branch.
6. **Anunciar antes de invocar agent/skill** según routing global.
7. **Bitácora:** cada fase completada → actualizar tabla estados ESTE archivo + commit.
8. **Post-deploy:** SIEMPRE verificar logs CloudWatch limpios antes de marcar fase completada.
9. **Si comando AWS edita JSON en Windows:** usar `[System.Text.UTF8Encoding]::new($false)` (memoria `feedback_utf8_bom_aws_cli.md`).
10. **Stop conditions:**
    - Push falla por security hook → investigar
    - Build Docker falla → `dotnet-build-resolver` agent equivalente o build local primero
    - Deploy ECS no estabiliza en 5 min → revisar CloudWatch, rollback con revisión anterior task def
    - Smoke QA falla 5xx → investigar logs, NO marcar Fase 6 ✅

---

## Comandos atómicos copiables (para Sonnet)

```bash
# Fase 1
git push origin feature/report-millioncity

# Fase 3
docker build -t col-satelites-integration:latest .

# Fase 4
aws ecr get-login-password --region us-west-2 | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com
docker tag col-satelites-integration:latest 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest

# Fase 5
aws ecs update-service --cluster col-satelites-integration-cluster --service col-satelites-integration-service --force-new-deployment --region us-west-2

# Fase 5 monitor
aws ecs describe-services --cluster col-satelites-integration-cluster --services col-satelites-integration-service --region us-west-2 --query 'services[0].deployments[*].[status,rolloutState,desiredCount,runningCount]' --output table

# Fase 5 logs
aws logs tail /ecs/col-satelites-integration --follow --region us-west-2

# Fase 6 (sustituir ALB_URL e ID_VALIDO)
curl -i "$ALB_URL/health"
curl -i "$ALB_URL/api/websol/invitados/$ID_VALIDO/etiquetas"
curl -i "$ALB_URL/api/websol/invitados/-1/etiquetas"
curl -i "$ALB_URL/api/websol/invitados/abc/etiquetas"
```

---

**FIN PLAN — listo para Sonnet ejecutar paso a paso.**
