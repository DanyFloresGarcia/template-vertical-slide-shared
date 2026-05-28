# **Secrets Manager**
Para este caso se van a crear 2 secretos uno para la base de datos y otra para GCP.

## A. Secreto Base de datos
1. Ir a **Almacenar un secreto nuevo**
1. Seleccionar **Otro tipo de Secreto**
1. En Pares clave-valor, seleccionar **Texto no cifrado** e ingresar el siguiente 
```json  
{

    "PromocionEjecucion": "Data Source=172.31.103.188,1492; Initial Catalog=bd_promocion_ejecucion; Persist Security Info=True; User Id=app_etl_prmoc_rw_reginvitadocartera; password=PASSWORD; TrustServerCertificate=True;"

}
```
4. Como Secret name: **secret-col-satelite-etl_insert_executive_destination**

‼️  **IMPORTANTE:** El password del usuario te lo compartira base de datos

## B. Secreto GCP
1. Ir a **Almacenar un secreto nuevo**
1. Seleccionar **Otro tipo de Secreto**
1. En Paintext pegar el json de service-account que brindará plataforma 
4. Como Secret name: **secret-col-satelite-etl_insert_executive_origin**

----------------------------------------------------------------------------------------------------------------------------------------------

# **Amazon SQS**
1. Ir a **Create queue**


|**Campo**|**Valor**|
|--|--|
| Type| Standard|
| Name | sqs-col-satelite-cartera_insert_execute |
| Configuration | Dejar valores por defecto |
| Encryption | Dejar valores por defecto |
| Access policy | Dejar valores por defecto |
| Redrive allow policy | Disabled |
| Dead-letter queue | Disabled |

----------------------------------------------------------------------------------------------------------------------------------------------

# **Creacion de Roles**
1. Se necesitara la creacion de un rol **role-col-prod-lambda-satelite-cartera_insert_executive** al que se va asignar al **Lambda** que se va a crear, este rol debe tener los permisos al:
- ARN  del SQS **sqs-col-satelite-cartera_insert_execute**
- ARN de los dos Secrets (**secret-col-satelite-etl_insert_executive_destination** y **secret-col-satelite-etl_insert_executive_origin**) que se van a utilizar para conectar a las Base de datos

2. Se necesitara la creacion de un rol **role-col-prod-eventbridge-satelite-cartera_insert_executive** al que se va asignar al **EventBridge** que se va a crear, este rol debe tener los permisos al:
- ARN  de SQS **sqs-col-satelite-cartera_insert_execute**

----------------------------------------------------------------------------------------------------------------------------------------------

# **Amazon Lambda**
1. Ir a **Create function**

|**Campo**|**Valor**|
|--|--|
| Type| Author from scratch|
| Function name |  lambda-col-satelite-cartera_insert_executive |
| Runtime | .NET10 (C#/F#/PowerShell) |
| Custom execution role | Habilitar y seleccionar el rol ****role-col-prod-lambda-satelite-cartera_insert_executive**** |

‼️  **IMPORTANTE:** El rol que se documenta es que la se habilitó para QA, **se debe seleccionar el rol asignado para porducción**.

2. Luego de crear el lambda ir a **Add trigger** 

|**Trigger Configuration**| **Valor** |
|--|--|
| Source | Seleccionar SQS |
| SQS queue | Seleccionar **sqs-col-satelite-cartera_insert_execute** |

**(*)** Todo lo demás valores dejarlo por dedault y dar en **Add**

3. En la sección **Code** de lambda 
- Ir a **Upload from** y seleccionar **.zip file**
- Seleccionar el .zip generado para el funcionamiento de todo el proceso de la ETL.

4. Seleccionar el lambda creado e ir **Configuration > Enviroment variables** y crear las siguientes variables: 

|**Key**| **Value** |
|--|--|
| DB_ETL_EXECUTIVE_SECRET_NAME | **secret-col-satelite-etl_insert_executive_destination** |
| FS_ETL_EXECUTIVE_SECRET_NAME | **secret-col-satelite-etl_insert_executive_origin** |
| SECRET_NAME | EtlExecutive |

5. Configuracion VPC:
Para este paso va requerir la configuacion de los siguientes campos:
- VPC
- Subnets
- Security groups

‼️ **Estos deben tener acceso a la base de datos de bd_promocion_ejecucion que esta en el servidor 172.31.103.188\reset,1492**

----------------------------------------------------------------------------------------------------------------------------------------------

# **Amazon EventBridge**
1. En el menú seleccionar **Schedules** y dar en **Create Schedule**
2. Step Specify schedule detail:

|**Campo**| **Valor** |
|--|--|
| Schedule name | eventbridge-col-satelite-cartera_insert_execute |
| Schedule group | default |
| Schedule pattern | Recurring Schedule |
| Time zone | (UTC-05:00) America/Lima |
| Schedule type | Cron-based schedule |
| Cron expression | cron ( 0 5 * * ? * ) |
| Flexible time window | Off |

3. Step Select target:

|**Campo**| **Valor** |
|--|--|
| Target API | Seleccionar **Templated targets** y seleccionar **Amazon SQS** |
| SendMessage | seleccionar sqs-col-satelite-cartera_insert_execute |
| MessageBody | { "SendMessage" : "Ejecutar_ETL_PROD" } |

4. Step Setting:

|**Campo**| **Valor** |
|--|--|
| Schedule state | Habilitarlo |
| Action after schedule completion | NONE |
| Retry policy and dead-letter queue (DLQ) | Deshabilitar Retry policy , Dead-letter queue (DLQ) = None |
| Permissions | Habilitar **Use existing role**, seleccionar el rol creado **role-col-prod-eventbridge-satelite-cartera_insert_executive** |