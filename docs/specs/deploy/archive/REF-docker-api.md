# SDD — Docker: API Host

## Objetivo

Contenerizar `src/Api` como imagen Docker lista para correr en local (docker-compose) y en AWS (ECR + Fargate/ECS).

## Imagen

| Campo | Valor |
|-------|-------|
| Base build | `mcr.microsoft.com/dotnet/sdk:10.0` |
| Base runtime | `mcr.microsoft.com/dotnet/aspnet:10.0` |
| Puerto expuesto | `8080` |
| Usuario | `appuser` (non-root) |
| Entrypoint | `dotnet Api.dll` |

## Build Context

- `Dockerfile` en **raiz del repo** (no en `src/Api/`)
- Build context = `.` — permite COPY de todos los proyectos (`src/`, `src/Shared/`, etc.)
- `.dockerignore` excluye: `bin/`, `obj/`, `tests/`, `docs/`, `.git`, `*.md`, `.env*`

## Variables de entorno requeridas

| Variable | Descripcion | Ejemplo |
|----------|-------------|---------|
| `ASPNETCORE_ENVIRONMENT` | `Production` en GCP/AWS, `Development` local | `Production` |
| `AWS_REGION` | Region AWS (solo modo Secret) | `us-west-2` |
| `AWS_ACCESS_KEY_ID` | Access key IAM (solo modo Secret) | `<secret>` |
| `AWS_SECRET_ACCESS_KEY` | Secret key IAM (solo modo Secret) | `<secret>` |
| `AWS_SESSION_TOKEN` | Session token IAM (opcional, solo modo Secret) | `<secret>` |
| `WebSol__Database__PromotionSecretName` | ARN secreto bd_promocion_ejecucion (modo Secret) | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` |
| `WebSol__Database__PromotionResultadoSecretName` | ARN secreto bd_promocion_resultado (modo Secret) | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` |
| `WebSol__Database__PromotionLocalConnection` | Connection string directa bd_promocion_ejecucion (modo Local) | `Server=10.99.202.4\DEMETER_QA,1482;Database=bd_promocion_ejecucion;...` |
| `WebSol__Database__PromotionResultadoLocalConnection` | Connection string directa bd_promocion_resultado (modo Local) | `Server=10.99.202.4\DEMETER_QA,1482;Database=bd_promocion_resultado;...` |
| `SpSchema__Proyeccion` | Override schema SP (opcional) | `sch_colsat` |
| `SpSchema__Ganadores` | Override schema SP (opcional) | `sch_colsat` |
| `SpSchema__Audiencia` | Override schema SP (opcional) | `sch_colsat` |
| `SpSchema__Participacion` | Override schema SP (opcional) | `sch_colsat` |

> En `ASPNETCORE_ENVIRONMENT=Production` los SpSchema se leen de `appsettings.Production.json` → todos `sch_colsat`. Variables de entorno pueden sobrescribir si necesario.

## Modos de conexion a base de datos

`WebSolConnectionFactory` (linea 30) decide el modo: si `SecretName` tiene valor, usa AWS Secrets Manager. Si esta vacio, usa `LocalConnection`.

### Modo AWS Secret (Produccion)

Requiere: `PromotionSecretName` + `PromotionResultadoSecretName` + credenciales AWS.

```env
ASPNETCORE_ENVIRONMENT=Production
AWS_REGION=us-west-2
AWS_ACCESS_KEY_ID=<key>
AWS_SECRET_ACCESS_KEY=<secret>
AWS_SESSION_TOKEN=<token>
WebSol__Database__PromotionSecretName=arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu
WebSol__Database__PromotionResultadoSecretName=arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu
```

La app obtiene los connection strings desde AWS Secrets Manager en runtime. El secreto determina la BD:
- **QA pre-prod**: `10.99.202.4,1482` (SRVQADB03\DEMETER_QA) — validado
- **Producción**: `10.99.199.27,1433` (MillionCity\PROMOTION) — pendiente

### Modo Local Connection (QA / Dev)

Requiere: `PromotionLocalConnection` + `PromotionResultadoLocalConnection`. Para forzar este modo en `Production`, setear `SecretName` a string vacio para sobrescribir `appsettings.Production.json`.

```env
ASPNETCORE_ENVIRONMENT=Production
WebSol__Database__PromotionSecretName=
WebSol__Database__PromotionResultadoSecretName=
WebSol__Database__PromotionLocalConnection=Server=10.99.202.4\DEMETER_QA,1482;Database=bd_promocion_ejecucion;User Id=sa;Password=<pwd>;TrustServerCertificate=true
WebSol__Database__PromotionResultadoLocalConnection=Server=10.99.202.4\DEMETER_QA,1482;Database=bd_promocion_resultado;User Id=sa;Password=<pwd>;TrustServerCertificate=true
```

No requiere credenciales AWS. DB QA: `10.99.202.4\DEMETER_QA,1482` (DemeterQA).

## docker-compose (local dev)

```yaml
services:
  api:
    build:
      context: .
      dockerfile: Dockerfile      # raiz del repo
    image: col-satelites-integration:latest
    container_name: col-satelites-api
    ports:
      - "8080:8080"
    env_file: .env                # nunca committear .env
    restart: unless-stopped
    healthcheck:
      test: ["CMD", "wget", "--spider", "-q", "http://localhost:8080/health"]
      interval: 30s
      timeout: 10s
      retries: 3
      start_period: 20s
```

> **Nota**: La imagen runtime (`aspnet:10.0`) no incluye `curl`. Se usa `wget --spider` disponible en Debian base.

## Multi-stage build (Dockerfile)

```
Stage 1 — build:
  sdk:10.0
  COPY *.csproj files → restore (cache layer)
  COPY . → publish Release → /app/publish

Stage 2 — final:
  aspnet:10.0
  adduser non-root (appuser)
  COPY --from=build /app/publish .
  EXPOSE 8080
  ENTRYPOINT dotnet Api.dll
```

## SpSchema en Production vs Development

| Ambiente | `appsettings` cargado | Schema SPs |
|----------|-----------------------|------------|
| `Development` | `appsettings.json` | `sch_proyeccion`, `sch_ganadores`, etc. |
| `Production` | `appsettings.Production.json` | `sch_colsat` (todos) |

## AWS ECR — Registro de Imagenes

| Campo | Valor |
|-------|-------|
| Account ID | `426985588491` |
| Region | `us-west-2` |
| Repositorio | `ecr-col-satelite-api-integracion` |
| URI completa | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion` |

### Comandos de despliegue

```bash
# 1. Login ECR
aws ecr get-login-password --region us-west-2 | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com

# 2. Build
docker build -t col-satelites-integration .

# 3. Tag
docker tag col-satelites-integration:latest 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest

# 4. Push
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
```

> **Nota**: En produccion, el ECS Task Definition apunta a esta URI. Al hacer push de `:latest`, forzar nuevo deploy del servicio ECS para que tome la imagen actualizada.

## Estado

`Implementado`
