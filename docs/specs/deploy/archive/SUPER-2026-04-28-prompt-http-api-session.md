# Prompt de arranque — Sesion API Gateway QA

> Copiar y pegar en sesion limpia de Claude Code (Sonnet).

---

```
Tarea: Crear HTTP API Gateway para exponer endpoints de ECS Fargate a QA.

## Plan consolidado

Lee el plan completo ANTES de ejecutar nada:
`docs/specs/deploy/plan-api-gateway-qa.md`

Ese archivo tiene: scope, infra existente, pasos exactos con comandos, guardrails, salidas por fallo, rollback.

## Reglas obligatorias

1. CHECKPOINT HUMANO antes de cada creacion AWS. Muestra comando exacto → espera mi OK → ejecuta.
2. DRY-RUN MENTAL antes de cada comando: di que esperas que pase y que vas a verificar.
3. NO eliminar nada sin mi OK explicito.
4. Si fallas 1 vez → STOP, diagnostica, muestra hallazgo. NO iteres solo.
5. UTF-8 sin BOM para JSON. Usar `[System.Text.UTF8Encoding]::new($false)`.
6. PowerShell para HTTP requests (no curl).
7. Todos los comandos con `--profile JackAcity --region us-west-2`.
8. NO tocar recursos existentes (ALB, ECS, TG, SG, IAM).

## Documentacion de referencia

Leer en orden:
1. `docs/specs/deploy/plan-api-gateway-qa.md` — plan con pasos, guardrails, rollback
2. `docs/specs/deploy/estado-deploy-aws.md` — estado actual infra AWS
3. `docs/specs/deploy/plantilla-despliegue-aws.md` — plantilla con nombres reales AWS
4. `docs/sessions/2026-04-28-ecs-deploy.md` — errores de sesion anterior (NO repetir)

## Flujo

1. Lee los 4 docs de referencia
2. Ejecuta pre-flight checks (estan en el plan)
3. Muestrame resultados pre-flight
4. Si todo OK, arranca paso 1 (VPC Link) con checkpoint humano
5. Continua paso a paso hasta verificacion 7/7 endpoints
6. Post-exito: actualiza docs, commit, comparte URL a QA

## Contexto rapido (no reemplaza los docs)

- ECS Fargate running, 7 endpoints healthy contra DemeterQA
- ALB interno, QA no puede acceder sin API Gateway
- HTTP API (apigatewayv2) elegido por simplicidad (sin NLB)
- Sin API Key (suficiente para QA, URL aleatoria)
- Branch: feature/report-millioncity
- Caveman mode full activo
```
