# ARCHIVO HISTORICO — NO USAR PARA DEPLOY

> **IMPORTANTE PARA CLAUDE:** Este archivo es referencia historica UNICAMENTE.
> NO usar estos nombres ni configuraciones para ejecutar comandos AWS.
> La version actualizada con nombres reales verificados contra infra AWS esta en:
> `docs/specs/deploy/plantilla-despliegue-aws.md`
>
> **Unico uso valido:** comparar versiones cuando el equipo pregunte
> "que cambio entre lo que pidio Dany y lo que realmente se creo en AWS".

---

## Origen

- **Autor:** Dany (equipo infra/DevOps)
- **Fecha creacion:** commit `dcc1440` (fase inicial del proyecto)
- **Proposito original:** guia para crear recursos AWS desde consola
- **Estado:** SUPERSEDED por `plantilla-despliegue-aws.md` (actualizada 2026-04-28)

## Por que se archivo

Los nombres de recursos creados en AWS Console no coincidieron con los propuestos en esta plantilla. Jack Aguilar verifico la infra real el 2026-04-28 y encontro discrepancias en nombres de Task Definition, Container, Cluster, Service, y variables de entorno. Se actualizo la plantilla principal con datos reales y se archivo esta version original.

## Tabla de discrepancias (referencia rapida)

| Recurso | Esta plantilla (Dany) | Real en AWS |
|---------|----------------------|-------------|
| Task Definition | `ecstaskdef-col-satelite-api-integracion` | `task-col-satelite-api_integracion` |
| Container | `col-satelites-api` | `contenedor-col-satelite-api_integracion` |
| Cluster | `ecscluster-col-satelite-api-integracion` | `ecs-col-satelite-cluster-api_integracion` |
| Service | `ecs-col-satelite-api-integracion` | `svc-col-satelite-api-integracion` |
| Env var DB | `DB_SECRET_NAME` | `WebSol__Database__PromotionSecretName` |
| Env var encrypt | `ENCRYPTION_KEY` | no existe en task def |
| ALB nombre | (no documentado) | `alb-col-qa-sat-api-integracion` |
| Target Group | (no documentado) | `tg-col-qa-sat-integ-8080` |
| VPC/Subnets/SG | (no documentados) | documentados en version actualizada |

> Lo que SI coincidio: Secret name, ECR repo name, region, account ID, puerto 8080, Fargate, subnets privadas.

---

## Contenido original (sin modificaciones)

---

# Plantilla de Despliegue AWS — Col Satélites Integración

## 1. Secrets Manager

1. Ir a **Almacenar un secreto nuevo**
2. Seleccionar **Otro tipo de Secreto**
3. En Pares clave-valor, seleccionar **Texto no cifrado** e ingresar:

```json
{
    "CONNECTION_PROMOTION_DB": "Data Source=<host>;Initial Catalog=<db>;User ID=<user>;Password=<password>;",
    "CONNECTION_PROMOTION_RESULTADO_DB": "Data Source=<host>;Initial Catalog=<db>;User ID=<user>;Password=<password>;"
}
```

4. Nombre del secreto: `secret-col-satelite-api-integracion`
5. Todo lo demás por default

> ARN actual: `arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu`

---

## 2. Amazon ECR

| Configuración | Valor |
|---------------|-------|
| Nombre repositorio | `ecr-col-satelite-api-integracion` |
| Etiquetas de imagen | Mutable |
| Cifrado | AES-256 |
| URI | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion` |

### Comandos Push

```bash
# Login
aws ecr get-login-password --region us-west-2 | docker login --username AWS --password-stdin 426985588491.dkr.ecr.us-west-2.amazonaws.com

# Tag
docker tag col-satelites-integration:latest 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest

# Push
docker push 426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest
```

---

## 3. Amazon ECS

### Task Definition

| Configuración | Valor |
|---------------|-------|
| Nombre | `ecstaskdef-col-satelite-api-integracion` |
| Infraestructura | AWS Fargate |
| Nombre contenedor | `col-satelites-api` |
| URI de imagen | `426985588491.dkr.ecr.us-west-2.amazonaws.com/ecr-col-satelite-api-integracion:latest` |
| Puerto | 8080 / TCP / HTTP |

Variables de entorno del contenedor:

| Variable | Valor |
|----------|-------|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `DB_SECRET_NAME` | ARN del secreto creado en paso 1 |
| `ENCRYPTION_KEY` | Clave AES (min 32 chars) |
| `AWS_REGION` | `us-west-2` |

### Cluster

| Configuración | Valor |
|---------------|-------|
| Nombre | `ecscluster-col-satelite-api-integracion` |
| Infraestructura | Solo Fargate |

### Servicio

| Configuración | Valor |
|---------------|-------|
| Nombre | `ecs-col-satelite-api-integracion` |
| Task Definition | `ecstaskdef-col-satelite-api-integracion` |
| Proveedor de capacidad | FARGATE |
| Versión plataforma | LATEST |
| Estrategia | Réplica |

### Redes

- VPC con subnets **privadas**
- Grupo de seguridad configurado
- IP pública **desactivada**

### Balanceador de Carga (ALB)

| Configuración | Valor |
|---------------|-------|
| Tipo | Application Load Balancer |
| Listener | HTTP:80 |
| Ruta health check | `/health` |
| Protocolo health check | HTTP |

---

## 4. API Gateway

### Crear API REST

| Configuración | Valor |
|---------------|-------|
| Nombre | `api-gateway-col-satelite-api-integracion` |
| Tipo endpoint | Regional |
| Política seguridad | TLS_2_0 |
| IP | IPv4 |

### Recurso Proxy

1. Crear recurso `{proxy+}`
2. Crear método → **Enlace de VPC**
3. Habilitar **Integración de proxy de VPC**
4. Método HTTP: **ANY**
5. VPC Link: seleccionar la de producción
6. Destino: DNS del balanceador + `/{proxy}`
7. Timeout: `29000` ms

### Clave de API

| Configuración | Valor |
|---------------|-------|
| Nombre | `key-col-satelite-api-integracion` |
| Generación | Automática |

### Plan de Uso

| Configuración | Valor |
|---------------|-------|
| Nombre | `usage-plan-col-satelite-api-integracion` |
| Limitación/Cuota | Deshabilitado |
| Asociar Key | `key-col-satelite-api-integracion` |

### CORS

- `Access-Control-Allow-Headers`: `*`
- `Access-Control-Allow-Origin`: URLs autorizadas del casino

### Implementar

1. Etapa: **production**
2. Asociar plan de uso con API + etapa

---

## 5. Resumen de Nombres

| Recurso | Nombre |
|---------|--------|
| Secret | `secret-col-satelite-api-integracion` |
| ECR Repo | `ecr-col-satelite-api-integracion` |
| Task Definition | `ecstaskdef-col-satelite-api-integracion` |
| Cluster | `ecscluster-col-satelite-api-integracion` |
| Servicio ECS | `ecs-col-satelite-api-integracion` |
| API Gateway | `api-gateway-col-satelite-api-integracion` |
| API Key | `key-col-satelite-api-integracion` |
| Plan de Uso | `usage-plan-col-satelite-api-integracion` |
