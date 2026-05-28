# Plan de Test — Feature Cartera

## Contexto

Migración de `tt_invt_invitado_ejecutivo` → `tt_invt_invitado_cartera`, 8 SPs nuevos bajo `sch_colsat`, endpoint ejecutivos cartera, y `SpSchemaOptions` para switcheo de esquema por ambiente.

## Fase 0: SpSchemaOptions (Unit Tests)

Verifica que config por ambiente funciona correctamente.

| # | Test | Archivo | Assert | Estado |
|---|------|---------|--------|--------|
| 1 | `Defaults_UseOriginalSchemas` | `Shared.UnitTests/SpSchemaOptionsTests.cs` | Defaults = `sch_proyeccion`, `sch_ganadores`, `sch_audiencia`, `sch_participacion` | Implementado |
| 2 | `GcpOverride_AllPointToSchColsat` | `Shared.UnitTests/SpSchemaOptionsTests.cs` | Override = todos `sch_colsat` | Implementado |

## Fase 1: Repos con esquema dinámico (Unit Tests)

Verifica que cada repo construye nombre SP correcto según config. FakeDbConnection captura el SP name sin ejecutar query real.

| # | Test | Archivo | Assert | Estado |
|---|------|---------|--------|--------|
| 3 | `GetLoteriaAcumulacion_UsesConfiguredSchema` (sch_proyeccion) | `WebSol.UnitTests/.../LoteriaAcumulacionRepositoryTests.cs` | SP = `sch_proyeccion.usp_reporte_loteria_acumulacion` | Implementado |
| 4 | `GetLoteriaAcumulacion_UsesConfiguredSchema` (sch_colsat) | ídem | SP = `sch_colsat.usp_reporte_loteria_acumulacion` | Implementado |
| 5 | `GetSorteoAcumulacion_UsesConfiguredSchema` (sch_proyeccion) | `WebSol.UnitTests/.../SorteoAcumulacionRepositoryTests.cs` | SP = `sch_proyeccion.usp_reporte_torneo_ranking` | Implementado |
| 6 | `GetSorteoAcumulacion_UsesConfiguredSchema` (sch_colsat) | ídem | SP = `sch_colsat.usp_reporte_torneo_ranking` | Implementado |
| 7 | `GetPromocionResultado_UsesConfiguredSchema` (sch_ganadores) | `WebSol.UnitTests/.../PromocionResultadoRepositoryTests.cs` | SP = `sch_ganadores.usp_reporte_promociones_mixtas_resultado` | Implementado |
| 8 | `GetPromocionResultado_UsesConfiguredSchema` (sch_colsat) | ídem | SP = `sch_colsat.usp_reporte_promociones_mixtas_resultado` | Implementado |
| 9 | `ListarEjecutivos_UsesConfiguredSchema` (sch_audiencia) | `WebSol.UnitTests/.../EjecutivoCarteraRepositoryTests.cs` | SP = `sch_audiencia.usp_listar_ejecutivos_cartera` | Implementado |
| 10 | `ListarEjecutivos_UsesConfiguredSchema` (sch_colsat) | ídem | SP = `sch_colsat.usp_listar_ejecutivos_cartera` | Implementado |

## Fase 2: Endpoint EjecutivosCartera (Unit Tests)

| # | Test | Archivo | Assert | Estado |
|---|------|---------|--------|--------|
| 11 | `HandleAsync_ReturnsListFromRepository` | `WebSol.UnitTests/Handlers/ListarEjecutivosCarteraHandlerTests.cs` | Handler devuelve lista del mock | Implementado |
| 12 | `HandleAsync_ReturnsEmptyList_WhenNoData` | ídem | Handler devuelve lista vacía sin error | Implementado |
| 13 | `HandleAsync_WrapsInSuccessResult` | ídem | `IsSuccess=true`, `Data[0].CodigoEjecutivo` correcto | Implementado |
| 14 | `HandleAsync_CallsRepository_Once` | ídem | Verify `Times.Once` en mock | Implementado |

## Fase 2b: Handlers MillionCity (Unit Tests)

Handlers existentes (GetLoteriaAcumulacion, GetSorteoAcumulacion, GetPromocionResultado) no tienen unit tests de handler. Misma cobertura que Fase 2.

| # | Test | Assert | Estado |
|---|------|--------|--------|
| 15 | `HandleAsync_ReturnsListFromRepository` | `WebSol.UnitTests/Handlers/GetLoteriaAcumulacionHandlerTests.cs` | Handler devuelve lista del mock | Implementado |
| 16 | `HandleAsync_CallsRepository_Once` | ídem | Verify `Times.Once` | Implementado |
| 17 | `HandleAsync_ReturnsListFromRepository` | `WebSol.UnitTests/Handlers/GetSorteoAcumulacionHandlerTests.cs` | Handler devuelve lista del mock | Implementado |
| 18 | `HandleAsync_CallsRepository_Once` | ídem | Verify `Times.Once` | Implementado |
| 19 | `HandleAsync_ReturnsListFromRepository` | `WebSol.UnitTests/Handlers/GetPromocionResultadoHandlerTests.cs` | Handler devuelve lista del mock | Implementado |
| 20 | `HandleAsync_CallsRepository_Once` | ídem | Verify `Times.Once` | Implementado |

## Fase 3: Integration Tests — SPs Alterados (WebApplicationFactory)

Requiere QA (DemeterQA) conectado. Verifica que endpoints siguen funcionando post-migración.

| # | SP Alterado | Endpoint | Test | Estado |
|---|-------------|----------|------|--------|
| 15 | `usp_reporte_loteria_acumulacion` | `GET /api/reportes/loteria/acumulacion` | Response 200, schema válido | Implementado |
| 16 | `usp_reporte_torneo_ranking` | `GET /api/reportes/sorteo/acumulacion` | Response 200, campo `NombreEjecutivo` presente | Implementado |
| 17 | `usp_reporte_promociones_mixtas_resultado` | `GET /api/reportes/sorteo/resultado` | Response 200, schema válido | Implementado |
| 18 | Nuevo: `usp_listar_ejecutivos_cartera` | `GET /api/websol/ejecutivos-cartera` | Response 200, Content-Type JSON | Implementado |
| 19 | ídem | ídem | Response contiene `codigoEjecutivo` y `nombreEjecutivo` | Implementado |
| 20 | ídem | ídem | Ningún item con `codigoEjecutivo = null` | Implementado |

## Fase 4: Regresión datos migrados (Queries directos en QA)

| # | Test | Assert | Estado |
|---|------|--------|--------|
| 21 | Conteo `tt_invt_invitado_cartera` | = 149,316 filas | Ejecutado (migración) |
| 22 | Ejecutivos distintos en cartera | > 0 | Ejecutado (corroborar_ejecutivos) |
| 23 | No hay `codigo_ejecutivo` no-numéricos | TRY_CAST sanity check | Ejecutado (corroborar_ejecutivos) |

## Prioridad de ejecución

1. **Fase 0 + 1** (tests 1-10): Implementados, solo mocks, sin BD
2. **Fase 2** (tests 11-14): Handler tests, solo mocks
3. **Fase 4** (tests 21-23): Ya ejecutados en QA
4. **Fase 3** (tests 15-20): Requiere QA conectado, WebApplicationFactory

## Proyectos de test

| Proyecto | Ubicación | Scope |
|----------|-----------|-------|
| `Shared.UnitTests` | `tests/Shared.UnitTests/` | SpSchemaOptions, SqlConnectionFactory, AwsSecrets |
| `WebSol.UnitTests` | `tests/WebSol.UnitTests/` | Repos con esquema dinámico, FakeDbConnection |
| `WebSol.IntegrationTests` | `tests/WebSol.IntegrationTests/` | Endpoints con WebApplicationFactory |

## Stack

- xUnit + FluentAssertions + Moq
- FakeDbConnection (custom helper en WebSol.UnitTests/Helpers/)
- `IOptions<SpSchemaOptions>` para inyectar esquema en tests

## Notas de implementación

- `EjecutivoDto` es `class` con `init` props (no `record` posicional) — Dapper requiere constructor sin parámetros para columnas snake_case
- `DefaultTypeMap.MatchNamesWithUnderscores = true` en `Program.cs` mapea `codigo_ejecutivo` → `CodigoEjecutivo`
- Tests de handler usan object initializer: `new EjecutivoDto { CodigoEjecutivo = 9535, NombreEjecutivo = "..." }`
