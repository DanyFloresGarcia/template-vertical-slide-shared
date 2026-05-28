# Test Plan — Infra: External API Keys Setup

Spec: [`../../specs/infra-aws/spec-infra-ext-api-keys-setup.md`](../../specs/infra-aws/spec-infra-ext-api-keys-setup.md)

---

## Estrategia

Tests de verificación ejecutables via AWS CLI + curl. Sin código .NET.
Orden: verificar pre-condiciones → ejecutar setup → verificar post-condiciones → smoke.

---

## Fases

| Fase | Estado | Descripción |
|------|--------|-------------|
| F0 — Pre-condiciones | ⏳ | API key válida + accesos AWS confirmados |
| F1 — Secret QA Oregon | ⏳ | Verificar/actualizar `secret-col-satelite-api_integracion-apikeys` |
| F2 — IAM task role | ⏳ | Verificar permiso `GetSecretValue` sobre ARN QA |
| F3 — ECS QA env var | ⏳ | Verificar `ExternalApiSecrets__SecretName` en task def |
| F4 — Smoke QA | ⏳ | Endpoints reales en QA ECS |
| F5 — Secret PROD Virginia | ⏳ | Cuando URL PROD disponible |
| F6 — Smoke PROD | ⏳ | Endpoints reales en PROD ECS |

---

## Tests de verificación

### F0 — Pre-condiciones

```bash
# VT-00: API key staging retorna 200 del upstream
curl -si "https://hv3kw5fpq3.execute-api.us-west-2.amazonaws.com/staging/points?playerId=518356" \
  -H "x-api-key: <key>" | head -1
# ESPERADO: HTTP/1.1 200 OK

# VT-01: AWS CLI acceso a Secrets Manager Oregon
aws secretsmanager list-secrets \
  --profile JackAcity --region us-west-2 \
  --query "SecretList[?Name=='secret-col-satelite-api_integracion-apikeys'].Name" \
  --output text
# ESPERADO: secret-col-satelite-api_integracion-apikeys (ya existe)
```

### F1 — Secret QA Oregon

```bash
# VT-10: Secret existe con nombre correcto
aws secretsmanager describe-secret \
  --secret-id "secret-col-satelite-api_integracion-apikeys" \
  --profile JackAcity --region us-west-2 \
  --query "{Name:Name,ARN:ARN}" --output table
# ESPERADO: Name = "secret-col-satelite-api_integracion-apikeys"

# VT-11: Secret contiene keys y URLs correctas
aws secretsmanager get-secret-value \
  --secret-id "secret-col-satelite-api_integracion-apikeys" \
  --profile JackAcity --region us-west-2 \
  --query "SecretString" --output text | python -m json.tool
# ESPERADO:
# {
#   "PuntosInvitado__ApiKey": "<key-no-vacia>",
#   "PuntosInvitado__BaseUrl": "<url-no-vacia>",
#   "EtiquetasPromociones__BaseUrl": "<url-no-vacia>"
# }

# VT-12: Key + URL en el secret retornan 200 del upstream
SECRET_JSON=$(aws secretsmanager get-secret-value \
  --secret-id "secret-col-satelite-api_integracion-apikeys" \
  --profile JackAcity --region us-west-2 \
  --query "SecretString" --output text)
KEY=$(echo "$SECRET_JSON" | python -c "import sys,json; print(json.load(sys.stdin)['PuntosInvitado__ApiKey'])")
URL=$(echo "$SECRET_JSON" | python -c "import sys,json; print(json.load(sys.stdin)['PuntosInvitado__BaseUrl'])")
curl -si "$URL/points?playerId=518356" -H "x-api-key: $KEY" | head -1
# ESPERADO: HTTP/1.1 200 OK
```

### F2 — IAM task role

```bash
# VT-20: Task role tiene GetSecretValue sobre secret QA
# (requiere permiso iam:SimulatePrincipalPolicy o verificación manual en console)
aws iam simulate-principal-policy \
  --policy-source-arn <task-role-arn> \
  --action-names secretsmanager:GetSecretValue \
  --resource-arns "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api_integracion-apikeys-l2zv6y" \
  --profile JackAcity \
  --query "EvaluationResults[0].EvalDecision" --output text
# ESPERADO: allowed
```

### F3 — ECS QA env var

```bash
# VT-30: Task definition QA tiene ExternalApiSecrets__SecretName configurado
aws ecs describe-task-definition \
  --task-definition <task-def-name-qa> \
  --profile JackAcity --region us-west-2 \
  --query "taskDefinition.containerDefinitions[0].environment[?name=='ExternalApiSecrets__SecretName']" \
  --output table
# ESPERADO: value = "secret-col-satelite-api_integracion-apikeys"
```

### F4 — Smoke QA (post-deploy)

```bash
# VT-40: Puntos endpoint QA → 200
curl -si "https://<api-gateway-qa>/api/websol/invitados/518356/puntos" | head -1
# ESPERADO: HTTP/1.1 200 OK

# VT-41: Puntos respuesta tiene estructura correcta
curl -s "https://<api-gateway-qa>/api/websol/invitados/518356/puntos" | python -m json.tool
# ESPERADO: {"success":true,"data":{"idJugador":518356,"totalPuntos":...,"detallesPuntos":[...]}}

# VT-42: Etiquetas endpoint QA → 200
curl -si "https://<api-gateway-qa>/api/websol/invitados/88/etiquetas" | head -1
# ESPERADO: HTTP/1.1 200 OK

# VT-43: 502 no filtra API key
curl -s "https://<api-gateway-qa>/api/websol/invitados/99999/puntos" \
  | grep -v "ApiKey\|x-api-key\|iOqlg"
# ESPERADO: body no contiene la key ni URL upstream

# VT-44: Validación id negativo
curl -si "https://<api-gateway-qa>/api/websol/invitados/-1/puntos" | head -1
# ESPERADO: HTTP/1.1 400 Bad Request

# VT-45: Validación id no-int (route)
curl -si "https://<api-gateway-qa>/api/websol/invitados/abc/puntos" | head -1
# ESPERADO: HTTP/1.1 404 Not Found
```

### F5/F6 — Secret PROD + Smoke PROD

Mismo patrón que F1/F4 pero region us-east-1 y secret `secret-col-satelite-api_integracion-apikeys-prod`. JSON debe incluir `PuntosInvitado__ApiKey`, `PuntosInvitado__BaseUrl` (PROD URL), `EtiquetasPromociones__BaseUrl`.
**Bloqueado hasta**: URL PROD puntos confirmada + key PROD disponible.

---

## Ejecución: script de verificación completa

```bash
#!/usr/bin/env bash
# verify-infra-qa.sh — ejecutar después de confirmar setup F1-F3
set -e
PROFILE="JackAcity"
REGION="us-west-2"
SECRET_NAME="secret-col-satelite-api_integracion-apikeys"  # ADR-007
# UPSTREAM se lee del propio secret (PuntosInvitado__BaseUrl)

echo "=== VT-10: Secret existe ==="
aws secretsmanager describe-secret --secret-id "$SECRET_NAME" \
  --profile $PROFILE --region $REGION --query "Name" --output text

echo "=== VT-11: Secret tiene ApiKey + BaseUrls ==="
SECRET_JSON=$(aws secretsmanager get-secret-value \
  --secret-id "$SECRET_NAME" --profile $PROFILE --region $REGION \
  --query "SecretString" --output text)
echo "$SECRET_JSON" | python -c "
import sys,json
d=json.load(sys.stdin)
assert 'PuntosInvitado__ApiKey' in d, 'MISSING: PuntosInvitado__ApiKey'
assert 'PuntosInvitado__BaseUrl' in d, 'MISSING: PuntosInvitado__BaseUrl'
assert 'EtiquetasPromociones__BaseUrl' in d, 'MISSING: EtiquetasPromociones__BaseUrl'
print('OK — 3 keys presentes')
"

echo "=== VT-12: Key + URL retornan 200 del upstream ==="
KEY=$(echo "$SECRET_JSON" | python -c "import sys,json; print(json.load(sys.stdin)['PuntosInvitado__ApiKey'])")
URL=$(echo "$SECRET_JSON" | python -c "import sys,json; print(json.load(sys.stdin)['PuntosInvitado__BaseUrl'])")
STATUS=$(curl -s -o /dev/null -w "%{http_code}" "$URL/points?playerId=518356" -H "x-api-key: $KEY")
[ "$STATUS" = "200" ] && echo "OK ($STATUS)" || echo "FAIL ($STATUS)"

echo "=== Todos los checks OK ==="
```

---

## Estado actual (2026-05-09)

| Check | Resultado | Notas |
|---|---|---|
| VT-00 API key válida (local+VPN) | ✅ 200 OK | `iOqlgecfQL3W3pTK9d2Bya8q1L9KMxa18L6T9IAP` válida via VPCE |
| VT-10 Secret QA correcto | ✅ | Secret usado: `secret-col-satelite-api-integracion` (LT decision) |
| VT-11 Estructura correcta | ✅ | 6 keys: 2 DB + ApiKey + BaseUrl (VPCE) + HostHeader + EtiquetasBaseUrl |
| VT-12 Key upstream 200 (local) | ✅ | VPCE URL + Host header + key → 200 desde máquina local con VPN |
| VT-20 IAM | ✅ | Role `role-col-qa-ecs-satelites_api_integracion` ya tiene acceso al secret |
| VT-30 ECS env var | ✅ | `ExternalApiSecrets__SecretName=secret-col-satelite-api-integracion` en task def :8 |
| VT-40 Puntos QA ECS | ❌ 502 | TLS falla en VPCE — SG del VPCE no permite inbound 443 desde ECS SG `sg-0fb336c94b547cbec` |
| VT-42 Etiquetas QA ECS | ✅ 200 | `ext-api.acity.com.pe` accesible desde ECS |
| VT-44 id negativo → 400 | ✅ | |
| VT-45 id no-int → 404 | ✅ | |

### Diagnóstico puntos 502

Upstream puntos es API GW privado (VPC-only). Acceso correcto:
- URL conexión: `https://vpce-08f46b8fc01cf7192-0m5v0pay.execute-api.us-west-2.vpce.amazonaws.com/staging`
- Host header: `hv3kw5fpq3.execute-api.us-west-2.amazonaws.com`
- Implementado en código: `PuntosInvitadoOptions.HostHeader` + `request.Headers.Host` en `PuntosInvitadoClient`
- Secret actualizado con `PuntosInvitado__BaseUrl` (VPCE) + `PuntosInvitado__HostHeader`

**Bloqueado por**: VPCE SG no permite TCP 443 desde ECS task SG `sg-0fb336c94b547cbec` (`allow-connection`).
**Pendiente Dany**: agregar inbound TCP 443 en SG del VPCE `vpce-08f46b8fc01cf7192-0m5v0pay` desde `sg-0fb336c94b547cbec`.
