# 01 — Secrets Manager + IAM

[← README](README.md) · [→ 02 ECR + ECS + ALB](02-ecr-ecs-alb.md)

---

## Secrets Manager

Almacena connection strings DB inyectadas en runtime al contenedor.

1. Ir a Consola AWS → Secrets Manager → Store a new secret.
2. Tipo: **Other type of secret** → **Plaintext**.
3. Pegar JSON (con password real provisto por DBA Cafu):

```json
{
  "CONNECTION_PROMOTION_DB": "Server=172.31.103.188\\RESET,1492;Database=bd_promocion_ejecucion;User Id=app_api_prmoc_satelites;Password=<PWD_DB_PROD>;TrustServerCertificate=true",
  "CONNECTION_PROMOTION_RESULTADO_DB": "Server=172.31.103.188\\RESET,1492;Database=bd_promocion_resultado;User Id=app_api_prmoc_satelites;Password=<PWD_DB_PROD>;TrustServerCertificate=true"
}
```

‼️ **IMPORTANTE — Backslash en nombre de servidor:**

En JSON, `\\` representa un solo `\` en el valor real. El nombre del servidor debe quedar como `172.31.103.188\RESET,1492` (un solo backslash).

**Error conocido PROD 2026-05-08:** Al pegar en la consola AWS (editor Plaintext), si se escribe `\\RESET` literalmente (dos backslashes visibles en el editor), la conexión falla porque el driver SQL recibe `172.31.103.188\\RESET` (doble backslash → host inválido).

**Verificar:** en el editor de la consola debe verse `\RESET`, no `\\RESET`. Si el editor muestra `\\`, borrar un backslash.

4. Configuración:

| Campo | Valor |
|---|---|
| Secret name | `secret-col-satelite-api_integracion_prod` |
| Encryption key | `aws/secretsmanager` (default) |
| Automatic rotation | Disabled (revisar luego con Cafu) |

5. Click **Store**. Anotar ARN del secret.

‼️ **IMPORTANTE:** Plataforma + DBA Cafu proveen password DB PROD. NO documentar valor en este runbook ni en Slack/email. Compartir solo por canal seguro al owner técnico (Jack).

‼️ **IMPORTANTE — UTF-8 sin BOM (actualización vía CLI):** Si actualizas el secret vía AWS CLI, el archivo JSON debe estar en UTF-8 sin BOM. PowerShell `Out-File -Encoding utf8` añade BOM e invalida el JSON. Usar:

```powershell
[System.IO.File]::WriteAllText("secret.json", $json, [System.Text.UTF8Encoding]::new($false))
aws secretsmanager put-secret-value `
  --secret-id secret-col-satelite-api_integracion_prod `
  --secret-string file://secret.json `
  --region us-east-1 --profile JackAcity
```

---

## IAM (permisos requeridos — roles los crea Plataforma)

‼️ **IMPORTANTE:** Plataforma (Angelo) crea y nombra los IAM Roles. Este runbook documenta los permisos requeridos. Los nombres reales y ARNs los provee Plataforma.

### A. Execution Role — `<EXECUTION_ROLE_ARN>`

Lo usa AWS infra para arrancar la task (pull image ECR, escribir logs). **No** necesita Secrets Manager.

| Acción | Recurso | Razón |
|---|---|---|
| `ecr:GetAuthorizationToken` | `*` | Login ECR |
| `ecr:BatchCheckLayerAvailability` | `arn:aws:ecr:us-east-1:426985588491:repository/ecr-col-satelite-api_integracion` | Pull layers |
| `ecr:GetDownloadUrlForLayer` | mismo | Pull layers |
| `ecr:BatchGetImage` | mismo | Pull image |
| `logs:CreateLogStream` | `arn:aws:logs:us-east-1:426985588491:log-group:/ecs/ecstskdef-col-satelite-api_integracion:*` | Stream stdout |
| `logs:PutLogEvents` | mismo | Push log events |

Equivalente managed: `AmazonECSTaskExecutionRolePolicy`.

‼️ **IMPORTANTE:** NO reutilizar un solo role para execution + task (anti-pattern least-privilege). Mantener separados.

### B. Task Role — `role-col-prod-ecs-satelites_api_integracion`

Lo usa el código de la app para llamadas AWS SDK en runtime.

| Acción | Recurso | Razón |
|---|---|---|
| `secretsmanager:GetSecretValue` | `arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-*` | `SqlConnectionFactory` llama `GetSecretValueAsync` en cada request de negocio |

> **Síntoma si falta:** container arranca, `/health` responde 200, endpoints de negocio devuelven 500. Causa: `AmazonSecretsManagerException` al intentar leer connection string DB.

**Policy inline (pegar en IAM console → Roles → `role-col-prod-ecs-satelites_api_integracion` → Add permissions → Create inline policy → JSON):**

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": "secretsmanager:GetSecretValue",
      "Resource": "arn:aws:secretsmanager:us-east-1:426985588491:secret:secret-col-satelite-api_integracion_prod-*"
    }
  ]
}
```

> El sufijo `-*` cubre el random suffix de 6 chars que AWS agrega al ARN del secret.

**Tras aplicar la policy:** ejecutar `force-new-deployment` del ECS Service (ver [05-deploy-procedure.md](05-deploy-procedure.md)) y re-correr smoke test.

⚠️ **Incidente PROD resuelto 2026-05-08:** Este permiso faltaba en el Task Role inicial. Síntoma: `/health` → 200, todos los endpoints de negocio → 500. Plataforma aplicó la policy inline y ejecutó `force-new-deployment`. Confirmado resuelto: `/health/ready` → 200 `{"status":"Ready","details":{"database":"Connected"}}`.
