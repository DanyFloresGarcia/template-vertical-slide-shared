# 06 — Contingencia + Contactos

[← 05 Deploy Procedure](05-deploy-procedure.md) · [→ README](README.md)

---

## Cuándo activar contingencia

‼️ **IMPORTANTE:** Esta es la primera versión productiva (`1.0.0`). NO existe rollback a versión anterior. La acción de contingencia es **desactivar Fargate** poniendo el service en `desired-count=0`.

| Síntoma | Acción |
|---|---|
| ALB target no pasa health check tras 5 min | Contingencia |
| 5xx spike >5% requests | Contingencia |
| Logs muestran stack trace recurrente | Contingencia |
| Smoke post-deploy falla 1+ endpoints | Contingencia |
| `EXECUTE permission denied` en endpoints de negocio | Escalar a Cafu (DBA) — NO contingencia |
| `{"message":"Internal server error"}` en `/health` también | Verificar VPC Link integración — ver [03-api-gateway.md](03-api-gateway.md) |

---

## GRANTs DBA requeridos en PROD

Antes de smoke test final, DBA Cafu debe ejecutar en servidor PROD (`172.31.103.188\RESET,1492`):

```sql
GRANT EXECUTE ON sch_colsat.usp_listar_ejecutivos_cartera              TO app_api_prmoc_satelites;
GRANT EXECUTE ON sch_colsat.usp_reporte_loteria_acumulacion            TO app_api_prmoc_satelites;
GRANT EXECUTE ON sch_colsat.usp_reporte_torneo_ranking                 TO app_api_prmoc_satelites;
GRANT EXECUTE ON sch_colsat.usp_reporte_promociones_mixtas_resultado   TO app_api_prmoc_satelites;
```

**Síntoma si faltan:** `/health` → 200, `/health/ready` → 200 (DB conecta), endpoints de negocio → 500 con `{"error":"The EXECUTE permission was denied on the object '...'"}`.

---

## Desactivar Fargate (contingencia)

```bash
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --desired-count 0 \
  --region us-east-1 --profile <plataforma-profile>

aws ecs wait services-stable \
  --cluster ecscluster-col-satelite-api_integracion \
  --services ecsserv-col-satelite-api_integracion \
  --region us-east-1 --profile <plataforma-profile>
```

---

## Reactivación post-fix

```bash
aws ecs update-service \
  --cluster ecscluster-col-satelite-api_integracion \
  --service ecsserv-col-satelite-api_integracion \
  --desired-count 2 \
  --task-definition ecstskdef-col-satelite-api_integracion:<NEW_REV> \
  --force-new-deployment \
  --region us-east-1 --profile <plataforma-profile>
```

‼️ **IMPORTANTE:** En releases futuros (`1.0.1+`), incorporar rollback ECS a revisión previa estable.

---

## Contactos

| Rol | Nombre | Cuándo escalar |
|---|---|---|
| Owner técnico / SE | **Jack Aguilar** — `jaaguilar@acity.com.pe` | Todo incidente — primer contacto |
| Líder Técnico | Dany Flores | Bloqueos cross-equipo, pases, alineación |
| Plataforma (deploy ECS, IAM, SG, VPC, ECR) | Angelo | Recursos PROD |
| DBA | Cafu | Permisos DB, performance SP, GRANTs |
| Upstream API (etiquetas-invitado) | Maycol | Endpoint `api-promociones-web` upstream |
| DNS Plataforma + Seguridad | Equipo Plataforma | Cloudflare proxy, registro NAME on-prem |
