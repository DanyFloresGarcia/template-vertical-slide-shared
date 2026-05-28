# Spec: Infra — Setup Secrets + IAM + ECS para External API Keys

**Feature**: `infra-aws/ext-api-keys-setup`
**Estado**: 📝 Draft
**Fecha**: 2026-05-09
**Relacionado con**: [`../secrets-refactor/spec-secrets-refactor-ext-api-keys.md`](../secrets-refactor/spec-secrets-refactor-ext-api-keys.md)

---

## Qué

Configurar la infraestructura AWS necesaria para que `Program.cs` pueda cargar
`PuntosInvitado:ApiKey` desde Secrets Manager en cada ambiente.

## Por qué

El código está listo (`GetKeyValuePairsAsync` + startup injection). Falta:
1. Secrets con naming correcto y key válida
2. IAM: task role con permiso `GetSecretValue` sobre los nuevos ARNs
3. ECS: env var `ExternalApiSecrets__SecretName` en cada task definition

---

## Convención de naming

Naming según ADR-006 (LT Dany Flores) + ADR-007 (Jack):

| Ambiente | Región | Secret Name | Estado |
|---|---|---|---|
| QA | us-west-2 (Oregon) | `secret-col-satelite-api_integracion-apikeys` | ✅ Existe |
| PROD | us-east-1 (Virginia) | `secret-col-satelite-api_integracion-apikeys-prod` | ⏳ Crear cuando URL PROD disponible |

### Secret QA existente

ARN: `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api_integracion-apikeys-l2zv6y`

Tiene estructura JSON correcta. Solo actualizar valor de `PuntosInvitado__ApiKey` si la key actual retorna 403.

---

## Estructura JSON del secret

```json
{
  "PuntosInvitado__ApiKey": "<api-key-valida>",
  "PuntosInvitado__BaseUrl": "<upstream-base-url>",
  "EtiquetasPromociones__BaseUrl": "<upstream-base-url>"
}
```

Convención `__` = separador ASP.NET Core hierarchy → mapea a `PuntosInvitado:ApiKey`, `PuntosInvitado:BaseUrl`, etc.

URLs van en secret por ambiente — QA y PROD apuntan a endpoints distintos sin redeploy de imagen.

Futuros servicios externos: agregar al mismo JSON:
```json
{
  "PuntosInvitado__ApiKey": "...",
  "PuntosInvitado__BaseUrl": "...",
  "EtiquetasPromociones__BaseUrl": "...",
  "OtroServicio__ApiKey": "...",
  "OtroServicio__BaseUrl": "..."
}
```

---

## Pasos de setup

### 1. Obtener API key válida de puntos staging

La key `iOqlgecfQL3W3pTK9d2Bya8q1L9KMxa18L6T9IAP` retorna `403 Forbidden`
del API Gateway (`hv3kw5fpq3.execute-api.us-west-2.amazonaws.com`).

**Acción**: solicitar a Maycol (owner del upstream) la key válida para staging.

Verificar antes de crear el secret:
```bash
curl -si "https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging/points?playerId=518356" \
  -H "x-api-key: <nueva-key>"
# Esperado: HTTP/1.1 200 OK + {"success":true,"data":{...}}
```

### 2. Actualizar secret QA (Oregon) — ya existe

El secret `secret-col-satelite-api_integracion-apikeys` ya existe. Si la key actual retorna 403, actualizar:

```bash
aws secretsmanager put-secret-value \
  --secret-id "secret-col-satelite-api_integracion-apikeys" \
  --secret-string '{
    "PuntosInvitado__ApiKey": "<key-staging-valida>",
    "PuntosInvitado__BaseUrl": "https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging",
    "EtiquetasPromociones__BaseUrl": "https://ext-api.acity.com.pe/api-promociones-web"
  }' \
  --region us-west-2 \
  --profile JackAcity
```

### 3. Crear secret PROD (Virginia) — cuando URL PROD disponible

```bash
aws secretsmanager create-secret \
  --name "secret-col-satelite-api_integracion-apikeys-prod" \
  --description "External API keys for Col.Satelites.Integration — PROD (us-east-1)" \
  --secret-string '{
    "PuntosInvitado__ApiKey": "<key-prod>",
    "PuntosInvitado__BaseUrl": "<url-prod-pendiente-maycol>",
    "EtiquetasPromociones__BaseUrl": "https://ext-api.acity.com.pe/api-promociones-web"
  }' \
  --region us-east-1 \
  --profile JackAcity
```

### 4. IAM — ECS task role

El task role necesita `secretsmanager:GetSecretValue` sobre los nuevos ARNs.

ARNs a agregar a la policy existente (execution role `execution-role-col-satelite-api_integracion`):
```
arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api_integracion-apikeys-l2zv6y
arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion-apikeys-prod*
```

Solicitarlo a DevOps/infra team (no tenemos permiso `iam:*` con el user actual).

### 5. ECS QA — agregar env var en task definition

En la task definition de QA (us-west-2):
```
ExternalApiSecrets__SecretName = secret-col-satelite-api_integracion-apikeys
```

Solicitarlo a DevOps/infra team o verificar si tenemos acceso ECS QA.

### 6. Actualizar appsettings.Production.json

Ya actualizado en `feature/websol-invitados`:
```json
"ExternalApiSecrets": {
  "SecretName": "secret-col-satelite-api_integracion-apikeys-prod"
}
```

---

## Diagrama de flujo (PROD)

```
ECS task boot
  → Program.cs lee ExternalApiSecrets:SecretName = "secret-col-satelite-api_integracion-apikeys-prod"
  → GetKeyValuePairsAsync("secret-col-satelite-api_integracion-apikeys-prod") → Secrets Manager us-east-1
  → {"PuntosInvitado__ApiKey": "prod-key"} → builder.Configuration["PuntosInvitado:ApiKey"]
  → AddWebSolModule lee ApiKey → HttpClient configurado
  → GET /api/websol/invitados/{id}/puntos → upstream call con key correcta
```

---

## Dependencias externas

| Dependencia | Owner | Estado |
|---|---|---|
| API key puntos staging válida | Maycol (upstream owner) | ❌ pendiente |
| API key puntos PROD + PROD URL | Maycol / DevOps | ❌ pendiente |
| IAM policy update (task role) | DevOps/infra | ❌ pendiente |
| ECS QA task definition update | DevOps/infra | ❌ pendiente |

---

## Definición de Done

- [ ] API key staging válida confirmada (curl retorna 200)
- [ ] Secret `secret-col-satelite-api_integracion-apikeys` (QA Oregon) con key válida confirmada
- [ ] Angelo: IAM `GetSecretValue` para execution role sobre ARN QA
- [ ] Dany: ECS QA task definition `ExternalApiSecrets__SecretName=secret-col-satelite-api_integracion-apikeys`
- [ ] Smoke QA: `GET /api/websol/invitados/518356/puntos` → 200
- [ ] Smoke QA: `GET /api/websol/invitados/88/etiquetas` → 200
- [ ] Secret `secret-col-satelite-api_integracion-apikeys-prod` creado en Virginia (cuando URL PROD disponible)
- [ ] IAM task role actualizado con ARN PROD
- [ ] Smoke PROD: ambos endpoints 200
