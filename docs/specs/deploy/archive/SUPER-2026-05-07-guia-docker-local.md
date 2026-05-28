# Guia Docker Local — Col Satelites Integracion

> Referencia rapida para levantar y probar la API dockerizada en entorno local.
> Para spec completa ver [archive/REF-docker-api.md](archive/REF-docker-api.md).

## Prerequisitos

- Docker Desktop corriendo
- AWS CLI configurado (profile `JackAcity`) — solo si modo Secret
- Imagen construida: `col-satelites-integration:1.0`

## Build

```powershell
docker build -t col-satelites-integration:1.0 .
```

Dockerfile multi-stage: `sdk:10.0` (build) → `aspnet:10.0` (runtime). Puerto 8080, usuario non-root `appuser`.

## Opcion 1: docker run con AWS Secrets (recomendado)

Usa AWS Secrets Manager para obtener connection strings. Secreto actual apunta a DemeterQA.

```powershell
$creds = aws configure export-credentials --profile JackAcity | ConvertFrom-Json

docker run -d --name col-satelites-smoke -p 9090:8080 `
  -e "ASPNETCORE_ENVIRONMENT=Production" `
  -e "AWS_REGION=us-west-2" `
  -e "AWS_ACCESS_KEY_ID=$($creds.AccessKeyId)" `
  -e "AWS_SECRET_ACCESS_KEY=$($creds.SecretAccessKey)" `
  -e "AWS_SESSION_TOKEN=$($creds.SessionToken)" `
  -e "WebSol__Database__PromotionSecretName=arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" `
  -e "WebSol__Database__PromotionResultadoSecretName=arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu" `
  col-satelites-integration:1.0
```

API disponible en `http://localhost:9090`.

## Opcion 2: docker run con connection string directa

Sin AWS. Requiere credenciales DB directas.

```powershell
docker run -d --name col-satelites-smoke -p 9090:8080 `
  -e "ASPNETCORE_ENVIRONMENT=Production" `
  -e "WebSol__Database__PromotionSecretName=" `
  -e "WebSol__Database__PromotionResultadoSecretName=" `
  -e "WebSol__Database__PromotionLocalConnection=Server=10.99.202.4\DEMETER_QA,1482;Database=bd_promocion_ejecucion;User Id=usr_app;Password=<pwd>;TrustServerCertificate=true" `
  -e "WebSol__Database__PromotionResultadoLocalConnection=Server=10.99.202.4\DEMETER_QA,1482;Database=bd_promocion_resultado;User Id=usr_app;Password=<pwd>;TrustServerCertificate=true" `
  col-satelites-integration:1.0
```

> Setear `PromotionSecretName=""` fuerza modo Local (sobrescribe appsettings.Production.json).

## Opcion 3: docker-compose

```powershell
docker compose up -d
```

Requiere archivo `.env` en raiz con variables de entorno (no se commitea). Ver [archive/REF-docker-api.md](archive/REF-docker-api.md) para lista completa.

## Verificar container

```powershell
# Status
docker ps --filter "name=col-satelites"

# Logs (ultimas 30 lineas)
docker logs col-satelites-smoke --tail 30

# Logs en vivo
docker logs col-satelites-smoke -f
```

## Endpoints disponibles

| Metodo | URL | Descripcion |
|--------|-----|-------------|
| GET | `http://localhost:9090/health` | Health check basico |
| GET | `http://localhost:9090/health/ready` | Readiness (DB + providers) |
| GET | `http://localhost:9090/api/websol/ejecutivos-cartera` | Lista ejecutivos cartera |
| GET | `http://localhost:9090/api/reportes/loteria/acumulacion?idDetalle={id}` | Acumulacion loteria |
| GET | `http://localhost:9090/api/reportes/sorteo/acumulacion?idDetalle={id}` | Acumulacion sorteo |
| GET | `http://localhost:9090/api/reportes/sorteo/resultado` | Resultado sorteo |
| GET | `http://localhost:9090/api/reportes/loteria/resultado` | Resultado loteria |

> Puerto 9090 = mapeo local. En docker-compose usa 8080.

## Smoke Test

Script automatizado:

```powershell
.\smoke-test-run.ps1
```

O pipeline completo (build + creds + run + smoke + cleanup):

```powershell
.\docs\specs\deploy\archive\EXEC-2026-04-28-fase8-build-push.ps1
```

## Evidencia Smoke Test — 2026-04-28

Contra DemeterQA (`10.99.202.4,1482`) via AWS Secrets Manager:

| # | Endpoint | HTTP | Registros | Observaciones |
|---|----------|------|-----------|---------------|
| 1 | `/health` | 200 | — | Healthy, v1.0.0 |
| 2 | `/health/ready` | 200 | — | DB Connected, Providers Loaded |
| 3 | `/api/websol/ejecutivos-cartera` | 200 | 40 | Lista completa ejecutivos |
| 4 | `/api/reportes/loteria/acumulacion?idDetalle=1153` | 200 | N | Puntos, tarjetas, ejecutivo asignado |
| 5 | `/api/reportes/sorteo/acumulacion?idDetalle=1` | 200 | 0 | idDetalle=1 sin data (valido) |
| 6 | `/api/reportes/sorteo/resultado` | 200 | 555 | Premios PEN 500, monedaPremio presente |
| 7 | `/api/reportes/loteria/resultado` | 200 | 280 | Premios PEN 471.70, fechaSorteo populated |

### Ejemplo respuesta — ejecutivos-cartera

```json
{
  "success": true,
  "data": [
    { "codigoEjecutivo": 44418736, "nombreEjecutivo": "Adriana Curay Quelopana" },
    { "codigoEjecutivo": 10502, "nombreEjecutivo": "ALEXANDER VILLEGAS BOLIVAR" }
  ]
}
```

### Ejemplo respuesta — sorteo/resultado

```json
{
  "success": true,
  "data": [
    {
      "posicion": 1,
      "cuenta": "80065346",
      "idJugadorOrigen": 1945,
      "alias": "HAIDETL07",
      "nombres": "HAIDE ROSALINA TORPOCO LEON",
      "premio": 500.0000,
      "monedaPremio": "PEN",
      "nombreEjecutivo": "Isabel Espinoza Comun"
    }
  ]
}
```

## Cleanup

```powershell
docker stop col-satelites-smoke && docker rm col-satelites-smoke
```

## Troubleshooting

| Problema | Causa | Solucion |
|----------|-------|----------|
| Container se detiene inmediatamente | Falta variable de entorno o secreto inaccesible | `docker logs col-satelites-smoke` |
| HTTP 000 con curl en Git Bash | IPv6 en Windows | Usar PowerShell: `Invoke-WebRequest` |
| "SP not found" | IP incorrecta en secreto | Verificar que secreto AWS apunta a `10.99.202.4,1482` |
| JSON parse error `0x0D` | Secreto pegado desde AWS Console | Usar `aws secretsmanager put-secret-value` via CLI |
| Health OK pero endpoints 500 | GRANTs faltantes | Verificar `usr_app` tiene EXECUTE en SPs de `sch_colsat` |
