API-COMUNICACIONES

Secrets Manager
Ir a Almacenar un secreto nuevo
Seleccionar Otro tipo de Secreto
En Pares clave-valor, seleccionar Texto no cifrado e ingresar el siguiente

{

    "Com" : "DataSource =localhost;Initial Catalog=BD_PromocionEjecutiva;User ID=sa;Password=12345678;",
    "ComConfirguraicon" : "Data Source=localhost;Initial Catalog=BD_PromocionEjecutiva;User ID=sa;Password=12345678;"
}

‼️ IMPORTANTE: el password del usuario app_api_comunicaciones te lo compartira base datos

1.Nombre de espacio ingresar secret-col-comunicaciones-api_comunicaciones_promociones

Todo lo demás por default
Amazon ECR
Configuración General:
Ingresar un nombre para el repositorio:
ecr-col-comunicaciones-api_comunicaciones_promocion

Configuración de etiquetas de imagen:
Seleccionar Mutable

Configuración de cifrado:
Seleccionar AES-256

Amazon ECS
Crear Definiciones de tareas
Configuración de definición de tareas:
Ingresar nombre para el task:
ecstaskdef-col-comunicaciones-api_comunicaciones_promocion

Requisitos de infraestructura:
Seleccionar AWS Fargate (lo demás por default)

Contenedor 1:
Ingresar nombre de contenedor
En URI de imagen, seleccionlar el repositorio creado y la última versión de la imagen
En puerto del contenedor, pro defecto 80, Protocolo TCP, Protocolo de la aplicación HTTP y Nombre del puerto 80
El resto de configuracion del contenedor dejar por default
Crear Clústeres
Configuración del clúster:
Ingresar nombre para el cluster:
ecscluster-col-comunicaciones-api_comunicaciones_promocion

Infraestructura:
Seleccionar Solo Fargate (lo demás por default)

Crear Servicio - Clúster
Ingresar nombre del servicio:
ecs-col-comunicaciones-api_comunicaciones_promocion

Detalle del servicio:
En Familia de definicion de tareas seleccionar la Definicion de tarea creada (lo demás dejar por default)

Entorno:
En Configuración informatica seleccionar Estrategia de proveedor de capacidad
En proveedor de capacidad seleccionar FARGATE
En versión de plataforma seleccionar LATEST
Configuración de implementación:
En estrategia de programacón seleccionar Réplica
Todo lo demás por default
Redes:
Las vpc tiene que ser sub nets privadas y con grupo de seguridad.
Desactivar IP pública
Equilibrio de carga (Balanceador):
Crear equilibrio de carga: api-comunicaciones-promociones
Seleccionar Usar un equilibrio de carga
En tipo de balanceador de carga seleccionar Balanceador de carga de aplicaciones
En Balanceador de carga de aplicaciones seleccionar Usar un baleanceador de carga existente
Balanceador de carga seleccionar el que se creo para el proyecto
Agente de escuha seleccionar Utilizar un agente de escucha existente y seleccionar HTTP:80
Grupo de destino seleccionar utilizar un grupo de destino existente seleccionar el nombre del grupo de destino acorde al balanceador, ruta de comprobación de desino /swagger/index.html y en protocolo de comprobación de estado HTTP
Gateway de API
Crear Clave de API:
Entrar a Geteway de API > Claves de API > Crear clave de API
Ingresar nombre key-api_comunicaciones_promocion
Seleccionar Generar automáticamente
Planes de uso:
Entrar a Geteway de API > Planes de uso > Crear plan de uso
Ingresar nombre usage-plan-api_comunicaciones_promocion
Limitacion controlada y Cuota desahabilitado
Asociar Plan de uso con Key:
Entrar a la key creada > Agregar al plan de uso
Ingresar nombre usage-plan-api_comunicaciones_promocion
Seleccionar en plan de uso creado y dar en guardar
Habilitar Cors:
Recursos > seleccionar proxy > Habilitar Cors
Ingresar nombre usage-plan-api_comunicaciones_promocion
Seccion Respuesta de puerta de enlace, no seleccionar ninguno
Access-Control-AllowHeaders poner *
Access-Control-Allow-Origin ingresar al url brindada https://acity-notificacions.netlify.app  (url de prueba) y la url del casino https://www.casinoatlanticcity.com )
Implementar API:
Termino de crear Cors seleccionar Implementar API
Etapa seleccionar Nueva Etapa
Nombre ingresar production
Planes de uso:
Seleccionar Planes de uso > Crear plan de uso
Seleccionar el Api creado
seleccionar la etapa creada
Configuración de la API:
Se va encontrar toda la configuracion realizada.
En esta caso encontraremos el Punto de enlace predeterminado

Crear API Gateway:
Clic en crear api > API REST
Seleccionar Nueva API
Ingresar Nombre de API. api-gateway-api_comunicaciones_promocion
Tipo de punto de conexion de la API, Regional
Politica de seguridad, TLS_2_0
Tipo de dirección IP IPv4
Clic en Crear Recurso, solo ingresar el nombre {proxy+}
Seleccionar {proxy+} y dar clic Crear metodo
Seleccioanr Enlace de VPC
Habilitar Ingreacion de proxy de VPC
Metodo de transferencia de respuesta, seleccionar Almacenamiento de búfer
Método de HTTP seleccionar ANY
Enalace de VPC, seleccionar la que corresponde para produccion
Destino de integración seleccionar el balanceador para produccion
URL del punto de enlace, ingresra el DNS de mi balanceador seguido de /{proxy}
Tiempo de espera de integracion, tener el valor de 29000
Acceso directo de cuerpo de la solicitud, seleccionar Cuando ninguna plantilla coincide con el encabezado content-type de la solicitud
En parametros de ruta de URL, En nombre ingresar proxy; En asignado de información ingresar method.request.path.proxy. En alamcenamiento de caché debe estar deshabilitado