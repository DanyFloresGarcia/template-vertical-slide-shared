# Plan de Test — Docker API

## Contexto

Verificar que `docker build` y `docker-compose up` funcionan correctamente para el host `Api`.

## Fase 1: Build local

| # | Test | Comando | Assert | Estado |
|---|------|---------|--------|--------|
| 1 | Build imagen sin errores | `docker build -t col-satelites-integration:test .` | Exit code 0, imagen creada | Pendiente |
| 2 | Imagen es non-root | `docker run --rm --entrypoint whoami col-satelites-integration:test` | Output = `appuser` | Pendiente |
| 3 | Puerto 8080 expuesto | `docker inspect` | `ExposedPorts` contiene `8080/tcp` | Pendiente |

## Fase 2: Run con docker-compose

| # | Test | Comando | Assert | Estado |
|---|------|---------|--------|--------|
| 4 | Compose up sin errores | `docker compose up -d` con `.env` válido | Container `col-satelites-api` en estado `running` | Pendiente |
| 5 | Health endpoint responde | `curl http://localhost:8080/health` | HTTP 200 | Pendiente |
| 6 | Scalar UI accesible | `curl http://localhost:8080/scalar/v1` | HTTP 200 | Pendiente |
| 7 | Endpoint ejecutivos-cartera responde | `curl http://localhost:8080/api/websol/ejecutivos-cartera` | HTTP 200, `"success":true` | Pendiente |

## Fase 3: Variables de entorno

| # | Test | Assert | Estado |
|---|------|--------|--------|
| 8 | Sin `DB_SECRET_NAME` → falla controlada | Container no crashea en pánico; log con error claro | Pendiente |
| 9 | `ASPNETCORE_ENVIRONMENT=Production` → schema `sch_colsat` | Log o respuesta refleja schema cloud (`sch_colsat`) | Pendiente |

## Comandos útiles

```bash
# Build
docker build -t col-satelites-integration:test .

# Run rápido
docker run --rm -p 8080:8080 --env-file .env col-satelites-integration:test

# Compose
docker compose up -d
docker compose logs -f api
docker compose down
```

## Stack

- Docker Engine / Docker Desktop
- `.env` copiado de `.env.example` con valores reales de DemeterQA
