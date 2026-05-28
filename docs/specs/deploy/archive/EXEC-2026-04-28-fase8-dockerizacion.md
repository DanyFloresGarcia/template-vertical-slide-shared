# SDD — Dockerización y Despliegue a ECR

**Estado**: Pendiente
**Responsable build+push**: Compañero (desde su PC con Docker Desktop)
**Responsable spec**: Jack Aguilar

---

## 1. Cómo Docker se conecta a los secretos

El contenedor **no tiene secretos hardcodeados**. Flujo en runtime:

```
Container arranca
  → Lee variables de entorno (DB_SECRET_NAME, FS_ETL_EXECUTIVE_SECRET_NAME)
  → AwsSecretsService llama a AWS Secrets Manager API
  → Obtiene connection strings / credenciales GCP
  → SqlConnectionFactory / FirestoreDbFactory crean conexiones
```

### SQL Server (PromotionDb, PromotionResultadoDb)

| Variable | Propósito |
|----------|-----------|
| `DB_SECRET_NAME` | ARN del secreto en AWS Secrets Manager |

El secreto contiene JSON con claves `CONNECTION_PROMOTION_DB` y `CONNECTION_PROMOTION_RESULTADO_DB`:

```json
{
    "CONNECTION_PROMOTION_DB": "Data Source=...;Initial Catalog=...;User ID=...;Password=...;",
    "CONNECTION_PROMOTION_RESULTADO_DB": "Data Source=...;Initial Catalog=...;User ID=...;Password=...;"
}
```

### Firestore (GCP)

| Variable | Propósito |
|----------|-----------|
| `FS_ETL_EXECUTIVE_SECRET_NAME` | ARN del secreto con service account JSON de GCP |

El secreto contiene el JSON completo del service account de GCP. `FirestoreDbFactory` extrae `project_id` y usa `JsonCredentials` para autenticarse.

### Credenciales AWS del contenedor

| Escenario | Autenticación AWS |
|-----------|-------------------|
| **Local (docker-compose)** | Env vars: `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `AWS_REGION` |
| **ECS Fargate (producción)** | IAM Task Role (sin access keys) |

> En ECS, el Task Role necesita permisos `secretsmanager:GetSecretValue` sobre los ARNs específicos.

### Fallback local (sin Docker)

Si `DB_SECRET_NAME` no está definida → `SqlConnectionFactory` lee de `appsettings.Development.json` → `ConnectionStrings:PromotionDb`.

---

## 2. Carpeta y prerrequisitos para el compañero

### Desde dónde ejecutar

```
col-satelites-integracion/          ← RAÍZ DEL REPO (aquí ejecutar todo)
├── Dockerfile                      ← Multi-stage build
├── docker-compose.yml              ← Dev local
├── .dockerignore                   ← Excluye tests, docs, .git
├── .env                            ← Variables reales (NO commitear)
└── src/
    ├── Api/                        ← Entrypoint: dotnet Api.dll
    ├── Modules/
    └── Shared/
```

**Ejecutar todos los comandos desde la raíz del repo** (donde está el `Dockerfile`).

### Prerrequisitos en la PC del compañero

- [ ] Docker Desktop corriendo
- [ ] AWS CLI configurado (`aws configure`) con account `426985588491`
- [ ] Git con acceso al repo
- [ ] Archivo `.env` con variables reales (copiar de `.env.example`)

---

## 3. Comandos paso a paso

```bash
# 0. Clonar / actualizar repo
git clone <repo-url> && cd col-satelites-integracion
# o si ya lo tiene:
git pull origin main

# 1. Build imagen
docker build -t col-satelites-integration .

# 2. Test local (opcional pero recomendado)
docker run -p 8080:8080 --env-file .env col-satelites-integration
# Verificar: curl http://localhost:8080/health → 200 OK

# 3. Login ECR
aws ecr get-login-password --region us-west-2 | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com

# 4. Tag con versión
docker tag col-satelites-integration:latest 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
docker tag col-satelites-integration:latest 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:v1.0.0

# 5. Push ambas tags
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:v1.0.0
```

---

## 4. Estrategia de versionamiento

### Tags de imagen

| Tag | Cuándo | Propósito |
|-----|--------|-----------|
| `latest` | Siempre | ECS apunta aquí por defecto |
| `v{MAJOR}.{MINOR}.{PATCH}` | Cada release | Rollback rápido a versión específica |
| `v{MAJOR}.{MINOR}.{PATCH}-rc.{N}` | Pre-release | Testing en QA antes de promover |

### Semver

| Cambio | Bump | Ejemplo |
|--------|------|---------|
| Breaking API change | MAJOR | `v1.0.0` → `v2.0.0` |
| Nueva feature, backward compatible | MINOR | `v1.0.0` → `v1.1.0` |
| Bug fix | PATCH | `v1.0.0` → `v1.0.1` |

### Flujo de release

```
develop → build → tag v1.1.0-rc.1 → push → test en QA
   ↓ (QA OK)
tag v1.1.0 + latest → push → force new deploy ECS
```

### Rollback

```bash
# Si v1.1.0 falla, re-tag la versión estable como latest
docker pull 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:v1.0.0
docker tag <image-id> 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
# Forzar nuevo deploy en ECS
aws ecs update-service --cluster ecscluster-col-satelite-api-integracion --service ecs-col-satelite-api-integracion --force-new-deployment --region us-west-2
```

---

## 5. Variables de entorno requeridas en producción

| Variable | Valor | Fuente |
|----------|-------|--------|
| `ASPNETCORE_ENVIRONMENT` | `Production` | ECS Task Definition |
| `DB_SECRET_NAME` | `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu` | ECS Task Definition |
| `FS_ETL_EXECUTIVE_SECRET_NAME` | ARN del secreto Firestore | ECS Task Definition |
| `ENCRYPTION_KEY` | Clave AES 32+ chars | ECS Task Definition (o Secrets Manager) |
| `AWS_REGION` | `us-west-2` | ECS Task Definition |

> En ECS Fargate: **NO** poner `AWS_ACCESS_KEY_ID` ni `AWS_SECRET_ACCESS_KEY`. Usar IAM Task Role.

---

## 6. Diagrama de conexión

```
┌─────────────────┐
│  ECS Container   │
│  (col-satelites) │
│                  │
│  env vars:       │
│  DB_SECRET_NAME  │──→ AWS Secrets Manager ──→ SQL Server (connection strings)
│  FS_ETL_*        │──→ AWS Secrets Manager ──→ GCP Service Account JSON
│                  │                                    │
│                  │                                    ▼
│                  │                              Firestore (GCP)
│  IAM Task Role   │──→ Permisos secretsmanager:GetSecretValue
└─────────────────┘
```

---

## 7. Checklist pre-deploy

- [ ] `.env` creado con valores reales (nunca commitear)
- [ ] `docker build` exitoso sin errores
- [ ] `docker run` local → `/health` responde 200
- [ ] Login ECR exitoso
- [ ] Push con tag `latest` + tag versión
- [ ] Secretos existen en AWS Secrets Manager con formato correcto
- [ ] IAM Task Role tiene permisos `secretsmanager:GetSecretValue`
- [ ] ECS Task Definition apunta a URI ECR correcta
- [ ] ECS Service forzó nuevo deployment
- [ ] Health check del ALB pasa (ruta `/health`)
