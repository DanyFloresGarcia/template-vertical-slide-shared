# Col.Satelites.Integration

Modular Monolith (.NET 10) con Vertical Slices para Atlantic City Casino. Dos hosts comparten modulos de negocio: Minimal API (HTTP) y AWS Lambda (event-driven ETL).

## Inicio Rapido

```bash
dotnet build                                # Build solucion completa
dotnet run --project src/Api                # API (Scalar UI: /scalar/v1)
dotnet test                                 # Todos los tests
dotnet test --collect:"XPlat Code Coverage" # Con cobertura
```

### Prerequisitos

- .NET 10 SDK
- SQL Server (QA: DemeterQA o local)
- AWS CLI (para Secrets Manager en produccion)
- Docker (opcional, para containerizar)

## Estructura

```
src/
├── Api/                              # Minimal API host (HTTP)
│   ├── Endpoints/                    # WebSolEndpoints, CRMAtlanticCloudEndpoints, HealthCheckEndpoints
│   ├── Middlewares/                  # SecurityHeaders → Correlation → Logging → Exception
│   ├── Security/Jwt/                # JwtOptions, JwtService, AuthorizationPolicies
│   ├── Common/                      # ApiResponse<T>, ErrorResponse, ApiConstants
│   ├── Extensions/                  # ServiceCollectionExtensions, MiddlewareExtensions
│   └── Program.cs
├── Workers/ETL.Lambda/               # AWS Lambda host (SQS event-driven)
│   ├── Functions/DataSyncFunction    # Generic ETL via IHandler
│   └── InsertExecutive/Function      # SQS → IngestData pipeline (standalone Lambda)
├── Modules/
│   ├── WebSol/                       # Promociones MillonCity (5 features, 4 repos)
│   │   ├── Features/                 # Vertical Slices (Query/Command + Handler + DTO)
│   │   ├── Infrastructure/           # Repositories (Dapper), Database (WebSolConnectionFactory)
│   │   └── Pipelines/               # LoggingPipelineDecorator
│   └── CRMAtlanticCloud/             # CRM customers (scaffold — 1 entity, 1 repo)
└── Shared/
    ├── Shared.Abstractions/          # Interfaces puras: IHandler, IS3Service, ISqsService, ISecretsService, ICryptoService, IDbConnectionFactory, IFirestoreDbFactory
    ├── Shared.Common/                # Guard, DateTimeProvider
    ├── Shared.Providers.Secrets/     # AWS Secrets Manager
    ├── Shared.Providers.Sql/         # SqlConnectionFactory (Dapper + ADO.NET)
    ├── Shared.Providers.S3/          # AWS S3
    ├── Shared.Providers.SQS/         # AWS SQS
    ├── Shared.Providers.DynamoDB/    # AWS DynamoDB
    ├── Shared.Providers.Firestore/   # Google Firestore (ETL guest portfolio)
    └── Shared.Providers.Crypto/      # Encryption

tests/
├── WebSol.UnitTests/                 # Handlers + Repositories (Moq, FakeDbConnection)
├── WebSol.IntegrationTests/          # HTTP tests via WebApplicationFactory
├── Shared.UnitTests/                 # SqlConnectionFactory, Firestore
└── Shared.IntegrationTests/          # SP duplicate detection, AWS Secrets Manager
```

**18 proyectos** (.csproj), todos `net10.0`. Solucion: `Col.Satelites.Integration.slnx`.

## Arquitectura

### Multi-Host Modular Monolith

```
Hosts (Api, ETL.Lambda)
  → Modules (WebSol, CRMAtlanticCloud)
    → Shared.Abstractions (interfaces only)
Hosts → Shared.Providers.* (concrete AWS/GCP implementations)
```

- **Modulos** son class libraries referenciadas por ambos hosts
- **Modulos solo dependen** de `Shared.Abstractions` (interfaces puras, sin AWS SDK)
- **Hosts eligen** que providers inyectar
- **isWorker flag**: `AddWebSolModule(config, isWorker: bool)` filtra registros DI por host

### Vertical Slices (WebSol)

Cada feature es carpeta autocontenida: `Query/Command` + `Handler` + `Item DTO`. Sin MediatR — pipeline manual via `IHandler<TRequest, TResponse>` con `LoggingPipelineDecorator`.

### Middleware (orden de registro)

1. `SecurityHeadersMiddleware`
2. `CorrelationMiddleware` (TraceId propagation)
3. `LoggingMiddleware`
4. `ExceptionMiddleware`

### Seguridad

- **API**: JWT (`JwtOptions`, `JwtService`, `AuthorizationPolicies`)
- **Lambda**: IAM roles

## API Endpoints

| Method | Path | Descripcion | Tag |
|--------|------|-------------|-----|
| GET | `/api/websol/ejecutivos-cartera` | Listar ejecutivos cartera | WebSol Cartera |
| GET | `/api/reportes/loteria/acumulacion` | Acumulacion loteria | Reportes MillionCity |
| GET | `/api/reportes/sorteo/acumulacion` | Acumulacion sorteo | Reportes MillionCity |
| GET | `/api/reportes/sorteo/resultado` | Resultado sorteo (promo IDs 41/40) | Reportes MillionCity |
| GET | `/api/reportes/loteria/resultado` | Resultado loteria (promo IDs 42,43/41,42) | Reportes MillionCity |
| GET | `/customers/{id}` | Customer por ID | CRM |
| GET | `/health` | Health check | Health |
| GET | `/health/ready` | Readiness check | Health |

**API docs**: Scalar UI en `/scalar/v1` (desarrollo). OpenAPI JSON en `/openapi/v1.json`.

## Database

**Stack**: Dapper (micro-ORM) + ADO.NET + SQL Server. Sin Entity Framework, sin migrations, sin InMemory.

### Connection Factories

| Factory | Bases de Datos | Uso |
|---------|---------------|-----|
| `WebSolConnectionFactory` | `bd_promocion_ejecucion`, `bd_promocion_resultado` | Endpoints WebSol (API) |
| `SqlConnectionFactory` | EtlExecutive | Lambda ETL |
| `FirestoreDbFactory` | Google Firestore | Lambda ETL guest portfolio |

### Environments

| Env | Server | Schemas | Secretos |
|-----|--------|---------|----------|
| Local Dev | DemeterQA on-prem (10.99.202.4\DEMETER_QA,1482) | `sch_proyeccion`, `sch_ganadores`, `sch_audiencia`, `sch_participacion` (o `sch_colsat`) | Connection strings locales en `appsettings.Development.json` |
| Cloud QA | AWS-RESET (172.32.2.152\RESET,1482) | `sch_colsat` (unificado) | AWS Secrets Manager ARN |
| Producción | 172.31.103.188\RESET,1492 (us-east-1) | `sch_colsat` (unificado) | `secret-col-satelite-api_integracion_prod` (ADR-006) |

Schemas configurables via `SpSchemaOptions` — local dev puede usar schemas separados, cloud usa `sch_colsat` unificado.

### Stored Procedures (produccion bajo `sch_colsat`)

| SP | Endpoint | DB |
|---|---|---|
| `usp_reporte_loteria_acumulacion` | `/api/reportes/loteria/acumulacion` | bd_promocion_ejecucion |
| `usp_reporte_torneo_ranking` | `/api/reportes/sorteo/acumulacion` | bd_promocion_ejecucion |
| `usp_reporte_promociones_mixtas_resultado` | `/api/reportes/*/resultado` | bd_promocion_resultado |
| `usp_listar_ejecutivos_cartera` | `/api/websol/ejecutivos-cartera` | bd_promocion_ejecucion |

Scripts SQL en `docs/scripts/cartera/`: `archive/2026-04-qa-migracion/` para ALTER en DemeterQA on-prem (ejecutado), `aws-reset/` para CREATE bajo `sch_colsat` en cloud.

### Migracion Cartera

Tabla `sch_audiencia.tt_invt_invitado_ejecutivo` migrada a `sch_audiencia.tt_invt_invitado_cartera`. Los 9 SPs fueron modificados para apuntar a nueva tabla. En DemeterQA on-prem se hizo ALTER; en AWS-RESET (cloud QA) se hizo CREATE directo.

- Spec migracion: `docs/specs/cartera/spec-migracion-cartera-qa.md`
- Scripts QA (secuencia): `00_recon` → `02_migrate_data` → `03_sp_impact` → `04-10_alter_usp_*` → `13_create_usp_listar` → `15_corroborar`
- Inventario objetos DB: `docs/specs/deploy/inventario-objetos-db-satelites.md`

### Dapper Config

`DefaultTypeMap.MatchNamesWithUnderscores = true` — mapeo automatico snake_case SQL → PascalCase C#.

## Lambda Functions

| Lambda | Trigger | Funcion |
|--------|---------|---------|
| **InsertExecutive** | SQS | `IngestDataHandler`: Firestore → SQL MERGE en `tt_invt_invitado_cartera` |
| **DataSyncFunction** | Generic | ETL via `IHandler<IngestDataCommand, Result>` |

Ambas registran providers (Secrets, Sql, Firestore) + WebSol module con `isWorker: true`.

Variables de entorno Lambda:
```bash
DB_ETL_EXECUTIVE_SECRET_NAME=secret-col-satelite-db_etl_executive
FS_ETL_EXECUTIVE_SECRET_NAME=secret-col-satelite-fs_etl_executive
```

## Docker

```bash
docker build -t col-satelites-integration .   # Build multi-stage
docker compose up -d                           # Run (api + healthcheck)
docker compose down                            # Stop
```

| Aspecto | Valor |
|---------|-------|
| Build image | `mcr.microsoft.com/dotnet/sdk:10.0` |
| Runtime image | `mcr.microsoft.com/dotnet/aspnet:10.0` |
| User | `appuser` (non-root) |
| Puerto | 8080 |
| Puerto PROD | 8080 container / 80 ALB (ver runbook-plataforma-v3.md) |
| Healthcheck | `GET /health` (30s interval, 3 retries) |
| Restart | `unless-stopped` |

### ECR QA (us-west-2)

```bash
aws ecr get-login-password --region us-west-2 | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com
docker tag col-satelites-integration:latest 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
```

### ECR PROD (us-east-1, naming ADR-006)

```bash
aws ecr get-login-password --region us-east-1 --profile JackAcity | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-east-1.amazonaws.com
docker tag col-satelites-integration:1.0.0 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0
docker push 426985588491.dkr.ecr.us-east-1.amazonaws.com/ecr-col-satelite-api_integracion:1.0.0
```

## Variables de Entorno

Archivo `.env` requerido en produccion (NO se commitea). Ver `.env.example` para template.

| Variable | Descripcion |
|----------|-------------|
| `ASPNETCORE_ENVIRONMENT` | `Production` / `Development` |
| `DB_SECRET_NAME` | ARN secreto SQL Server principal |
| `ENCRYPTION_KEY` | Clave encriptacion (min 32 chars) |
| `AWS_REGION` | `us-west-2` |
| `AWS_ACCESS_KEY_ID` | Credencial AWS |
| `AWS_SECRET_ACCESS_KEY` | Credencial AWS |

## Tests

```bash
dotnet test                                          # Todos
dotnet test --filter "FullyQualifiedName~WebSol"     # Un modulo
dotnet test --filter "ClassName=LoteriaResultadoTests" # Una clase
dotnet test --collect:"XPlat Code Coverage"          # Con cobertura
```

| Stack | Paquete |
|-------|---------|
| Framework | xUnit |
| Assertions | FluentAssertions |
| Mocking | Moq |
| Integration | WebApplicationFactory (`Microsoft.AspNetCore.Mvc.Testing`) |
| Coverage | coverlet.collector |

**Cobertura minima**: 80%. TDD obligatorio (spec + test plan antes de codigo).

### Test Doubles (WebSol.UnitTests)

`FakeDbConnection` + `FakeDataReader` + `FakeParameterCollection` en `Helpers/`. Patron: `BuildRepoMock()` → mock handler → verify calls.

## Dependencias Principales

| Paquete | Version | Uso |
|---------|---------|-----|
| Dapper | 2.1.72 | Micro-ORM |
| Microsoft.Data.SqlClient | 6.0.1 | SQL Server |
| Scalar.AspNetCore | 2.14.1 | API docs UI |
| AWSSDK.SecretsManager | 3.7.400 | Secrets |
| AWSSDK.S3 | 3.7.400 | S3 |
| AWSSDK.SQS | 3.7.400 | SQS |
| AWSSDK.DynamoDBv2 | 3.7.400 | DynamoDB |
| Google.Cloud.Firestore | 3.11.0 | Firestore |
| Amazon.Lambda.Core | 2.8.1 | Lambda runtime |
| System.IdentityModel.Tokens.Jwt | 8.0.1 | JWT |

## Configuracion (appsettings)

| Seccion | Descripcion | Varia por env |
|---------|-------------|---------------|
| `Database` | Secret names para conexiones SQL | Si |
| `WebSol.Database` | Connection strings / secret names WebSol | Si |
| `SpSchema` | Nombres de schemas para SPs (`sch_colsat` en prod, separados en QA) | Si |

## Documentacion

```
docs/
├── README.md              # Metodologia de documentacion
├── guides/                # Guias operativas (deploy, onboarding)
├── specs/                 # Design specs (SDD, decisiones arquitectura)
│   ├── cartera/           # Feature cartera (migracion, endpoints, SPs)
│   └── deploy/            # Deploy specs (Docker, ECR, inventario DB)
├── test-plans/            # Estrategias y casos de prueba
├── scripts/               # SQL scripts ejecutables
│   └── cartera/           # archive/ (ALTER on-prem ejecutado) + aws-reset/ (CREATE cloud)
├── evidence/              # Resultados de ejecucion (logs, evidencia QA)
└── requests/              # Solicitudes formales (permisos DBA, infra)
```

## Workflow de Desarrollo

1. **Spec primero**: `docs/specs/<feature>/spec-*.md`
2. **Test plan**: `docs/test-plans/<feature>/test-plan.md`
3. **TDD**: Tests (RED) → Implementacion (GREEN) → Refactor
4. **Cobertura**: 80%+ minimo
5. **SQL**: Scripts manuales en `docs/scripts/`. DBA debe ejecutar antes de deploy.

No hay CI/CD automatizado. Deploy manual via Docker + ECR.
