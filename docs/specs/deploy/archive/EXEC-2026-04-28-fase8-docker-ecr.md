# Spec Fase 8 — Docker Build + Smoke Test + ECR Push

**Responsable**: Jack Aguilar
**Estado**: En progreso — smoke test QA PASS (DemeterQA 10.99.202.4), pendiente validación en producción (MillionCity 10.99.199.27)
**Prereq**: 74/74 tests verdes, Docker Desktop corriendo, `$env:AWS_PROFILE = "JackAcity"`

---

## Variables

| Variable | Valor |
|----------|-------|
| Imagen local | `col-satelites-integration:1.0` |
| ECR URI | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest` |
| AWS Account | `426985588491` |
| AWS Region | `us-west-2` |
| AWS Profile | `JackAcity` |
| Container port | `8080` |
| Host port | `9090` |
| Container name | `col-satelites-smoke` |
| Promotion ARN | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` |
| PromotionResultado ARN | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` |

---

## Paso 1 — Docker Build

**Comando:**
```powershell
docker build -t col-satelites-integration:1.0 .
```

**Ejecutar desde:** raiz del repo (`C:\Users\jaaguilar\Documents\dev\col-satelites-integracion`)

**Criterio exito:**
- Exit code 0
- Output: `Successfully built` / `naming to docker.io/library/col-satelites-integration:1.0`
- `docker images col-satelites-integration` muestra la imagen

**Criterio fallo:**
- Cualquier `ERROR` en el output
- Exit code != 0

---

## Paso 2 — Run Container

Dos modos de ejecucion segun el entorno de base de datos.

### Modo AWS Secret (QA pre-prod / producción)

Usa `PromotionSecretName` / `PromotionResultadoSecretName` para obtener connection strings desde AWS Secrets Manager. El secreto determina a qué servidor apunta:
- **QA pre-prod**: `10.99.202.4,1482` (SRVQADB03\DEMETER_QA)
- **Producción**: `10.99.199.27,1433` (MillionCity) — pendiente

**Obtener credenciales del profile JackAcity:**
```powershell
$creds = aws configure export-credentials --profile JackAcity | ConvertFrom-Json
$env:AWS_ACCESS_KEY_ID     = $creds.AccessKeyId
$env:AWS_SECRET_ACCESS_KEY = $creds.SecretAccessKey
$env:AWS_SESSION_TOKEN     = $creds.SessionToken  # si es role temporal
```

**Comando:**
```powershell
docker run -d `
  --name col-satelites-smoke `
  -p 9090:8080 `
  -e ASPNETCORE_ENVIRONMENT=Production `
  -e AWS_REGION=us-west-2 `
  -e AWS_ACCESS_KEY_ID=$env:AWS_ACCESS_KEY_ID `
  -e AWS_SECRET_ACCESS_KEY=$env:AWS_SECRET_ACCESS_KEY `
  -e AWS_SESSION_TOKEN=$env:AWS_SESSION_TOKEN `
  -e WebSol__Database__PromotionSecretName="arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" `
  -e WebSol__Database__PromotionResultadoSecretName="arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" `
  col-satelites-integration:1.0
```

### Modo Local (QA/testing)

Usa `PromotionLocalConnection` / `PromotionResultadoLocalConnection` con connection strings directos a DemeterQA (10.99.202.4\DEMETER_QA,1482). **Requiere** setear `PromotionSecretName` y `PromotionResultadoSecretName` a vacio para que no tome los valores de `appsettings.Production.json`.

**Comando:**
```powershell
docker run -d `
  --name col-satelites-smoke `
  -p 9090:8080 `
  -e ASPNETCORE_ENVIRONMENT=Production `
  -e WebSol__Database__PromotionSecretName="" `
  -e WebSol__Database__PromotionResultadoSecretName="" `
  -e WebSol__Database__PromotionLocalConnection="Server=10.99.202.4\DEMETER_QA,1482;Database=Promotion;User Id=<user>;Password=<pass>;TrustServerCertificate=true" `
  -e WebSol__Database__PromotionResultadoLocalConnection="Server=10.99.202.4\DEMETER_QA,1482;Database=PromotionResultado;User Id=<user>;Password=<pass>;TrustServerCertificate=true" `
  col-satelites-integration:1.0
```

> **Nota:** Reemplazar `<user>` y `<pass>` con credenciales reales de DemeterQA. No se necesitan credenciales AWS en este modo.

**Criterio exito (ambos modos):**
- Container ID devuelto (64 hex chars)
- `docker ps` muestra `col-satelites-smoke` con `STATUS: Up`
- Despues de 3s: `docker logs col-satelites-smoke` contiene `Application started`

---

## Paso 3 — Smoke Test: 5 Endpoints

Esperar 5s despues de `docker run` antes de hacer requests.

> **Importante:** En Windows, `curl.exe` puede fallar con HTTP 000 por problemas de IPv6. Usar `Invoke-WebRequest` en su lugar. Script automatizado disponible en `docs/specs/deploy/smoke-test.ps1`.

### 3.1 /health

```powershell
Invoke-WebRequest http://localhost:9090/health
```

**Criterio exito:** HTTP 200, body contiene `"status":"Healthy"` o `"status":"healthy"`

---

### 3.2 /api/websol/ejecutivos-cartera

```powershell
Invoke-WebRequest http://localhost:9090/api/websol/ejecutivos-cartera
```

**Criterio exito:** HTTP 200, body es array JSON (puede estar vacio `[]`).

---

### 3.3 /api/reportes/loteria/acumulacion

```powershell
Invoke-WebRequest "http://localhost:9090/api/reportes/loteria/acumulacion?idDetalle=1"
```

**Criterio exito:** HTTP 200.

---

### 3.4 /api/reportes/sorteo/acumulacion

```powershell
Invoke-WebRequest "http://localhost:9090/api/reportes/sorteo/acumulacion?idDetalle=1"
```

**Criterio exito:** HTTP 200.

---

### 3.5 /api/reportes/loteria/resultado

```powershell
Invoke-WebRequest http://localhost:9090/api/reportes/loteria/resultado
```

**Criterio exito:** HTTP 200.

---

## Paso 4 — Stop + Remove Container

```powershell
docker stop col-satelites-smoke
docker rm col-satelites-smoke
```

**Criterio exito:** Sin errores. Solo ejecutar si smoke tests pasaron.

---

## Paso 5 — ECR Push

```powershell
# Login ECR
aws ecr get-login-password --region us-west-2 --profile JackAcity |
  docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com

# Tag
docker tag col-satelites-integration:1.0 `
  426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest

# Push
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
```

**Criterio exito:**
- Login: `Login Succeeded`
- Push: lineas de progreso terminan en `digest: sha256:...`
- Verificar: `aws ecr describe-images --repository-name ecr-col-satelite-api-integracion --region us-west-2 --profile JackAcity`

---

## Versionamiento de Imagen

| Tag | Cuándo | Propósito |
|-----|--------|-----------|
| `latest` | Siempre | ECS apunta aquí por defecto |
| `v{MAJOR}.{MINOR}.{PATCH}` | Cada release | Rollback rápido a versión específica |
| `v{MAJOR}.{MINOR}.{PATCH}-rc.{N}` | Pre-release | Testing en QA antes de promover |

### Rollback

```bash
# Si vX.Y.Z falla, re-tag versión estable como latest
docker pull 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:v1.0.0
docker tag <image-id> 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
aws ecs update-service --cluster ecscluster-col-satelite-api-integracion --service ecs-col-satelite-api-integracion --force-new-deployment --region us-west-2
```

---

## Logs y Detección de Objetos Rotos

### Local (Docker)

```powershell
# Logs en tiempo real
docker logs -f col-satelites-smoke

# Últimas 50 líneas
docker logs --tail 50 col-satelites-smoke

# Filtrar errores
docker logs col-satelites-smoke 2>&1 | Select-String "fail|error|exception|unhandled" -CaseSensitive:$false
```

### Errores comunes en logs

| Patrón en log | Causa | Acción |
|---------------|-------|--------|
| `Could not find stored procedure 'sch_colsat.usp_*'` | SP no creado en BD target | Ejecutar scripts `docs/scripts/cartera/gcp/` |
| `Login failed for user` | Credenciales DB incorrectas | Verificar secreto en AWS Secrets Manager |
| `Cannot open database` | BD no existe o nombre incorrecto | Verificar connection string en secreto |
| `A network-related or instance-specific error` | SQL Server inaccesible desde container | Verificar red/firewall, container debe alcanzar IP del server |
| `Access to XMLHttpRequest ... blocked by CORS` | CORS no configurado en API Gateway | Configurar headers en API Gateway |
| `Unhandled exception. System.InvalidOperationException` | Config faltante (secret name o local conn) | Verificar env vars del container |
| `The SSL connection could not be established` | TrustServerCertificate faltante | Agregar `TrustServerCertificate=true` al conn string |

### Producción (CloudWatch / ECS)

```bash
# Ver logs del servicio ECS
aws logs tail /ecs/col-satelite-api-integracion --follow --region us-west-2 --profile JackAcity

# Últimos 30 minutos
aws logs tail /ecs/col-satelite-api-integracion --since 30m --region us-west-2 --profile JackAcity

# Filtrar errores
aws logs filter-log-events \
  --log-group-name /ecs/col-satelite-api-integracion \
  --filter-pattern "?error ?exception ?fail" \
  --region us-west-2 --profile JackAcity

# Estado del servicio ECS
aws ecs describe-services \
  --cluster ecscluster-col-satelite-api-integracion \
  --services ecs-col-satelite-api-integracion \
  --region us-west-2 --profile JackAcity \
  --query "services[0].{status:status,running:runningCount,desired:desiredCount,events:events[:5]}"
```

---

## Checklist Final

- [ ] Paso 1: Build exitoso (exit 0)
- [ ] Paso 2: Container arriba, `Application started` en logs
- [ ] Paso 3.1: `/health` → 200
- [ ] Paso 3.2: `/health/ready` → 200
- [ ] Paso 3.3: `/api/websol/ejecutivos-cartera` → 200
- [ ] Paso 3.4: `/api/reportes/loteria/acumulacion?idDetalle=1` → 200
- [ ] Paso 3.5: `/api/reportes/sorteo/acumulacion?idDetalle=1` → 200
- [ ] Paso 3.6: `/api/reportes/sorteo/resultado` → 200
- [ ] Paso 3.7: `/api/reportes/loteria/resultado` → 200
- [ ] Paso 4: Container limpiado
- [ ] Paso 5: Push a ECR con digest confirmado
- [ ] Paso 6: `docker logs` sin errores/exceptions

---

## Troubleshooting

| Error | Causa probable | Fix |
|-------|---------------|-----|
| `Cannot connect to Docker daemon` | Docker Desktop no corriendo | Reiniciar Docker Desktop |
| `Access denied` en pidfile | Docker Desktop crash | Reiniciar PC o matar procesos Docker |
| Container exits immediately | App error en startup | `docker logs col-satelites-smoke` |
| HTTP 500 en endpoint | Secret no accesible | Verificar `AWS_ACCESS_KEY_ID` en container |
| `no basic auth credentials` en ECR | Login expirado | Repetir `aws ecr get-login-password` |
| `repository does not exist` | ECR repo no creado | `aws ecr create-repository --repository-name ecr-col-satelite-api-integracion` |
| `curl.exe` HTTP 000 | IPv6 issue en Windows | Usar `Invoke-WebRequest` o `curl.exe -4` |
| `SP not found sch_colsat.*` | SPs no deployados en BD target | Ejecutar scripts de `docs/scripts/cartera/gcp/` incluyendo `00_create_schema_*.sql` primero |
| `Unable to get IAM security credentials` | Modo AWS Secret sin credenciales | Pasar `AWS_ACCESS_KEY_ID`/`SECRET`/`TOKEN` o cambiar a Modo Local |
| `sch_audiencia/sch_proyeccion SP not found` | Override de SpSchema usando schemas viejos | Eliminar env vars de SpSchema override, dejar que `appsettings.Production.json` use `sch_colsat` |
