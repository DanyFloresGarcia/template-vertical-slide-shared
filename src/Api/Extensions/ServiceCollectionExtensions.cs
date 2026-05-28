using Api.Security.Jwt;
using Api.Security.Policies;

namespace Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddAuthorizationPolicies();
        services.AddSingleton(new JwtOptions());
        services.AddSingleton<JwtService>();
        services.AddEndpointsApiExplorer();

        return services;
    }

    public static IServiceCollection AddOpenApiDocumentation(this IServiceCollection services)
    {
        services.AddOpenApi("v1", options =>
        {
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Info.Title = "Col Satélites Integration API";
                document.Info.Version = "v1";
                document.Info.Description =
                    """
                    API de integración para reportes del sistema de promociones Atlantic City Casino.

                    ## Módulos

                    ### Reportes MillionCity
                    Endpoints para consultar reportes de acumulación y resultados de las promociones MillonCity (Sorteos y Loterías).
                    Migrados desde WebSol PHP a .NET 10 con acceso directo a Stored Procedures en SQL Server.

                    **Base de datos:**
                    - `bd_promocion_ejecucion` → Reportes de acumulación (ranking de puntos/tickets)
                    - `bd_promocion_resultado` → Reportes de resultados (ganadores con premios)

                    **Stored Procedures:**
                    | SP | Endpoints |
                    |----|-----------|
                    | `sch_proyeccion.usp_reporte_loteria_acumulacion` | Lotería Acumulación |
                    | `sch_proyeccion.usp_reporte_torneo_ranking` | Sorteo Acumulación |
                    | `sch_ganadores.usp_reporte_promociones_mixtas_resultado` | Sorteo Resultado, Lotería Resultado |

                    **Valores de idDetalle:**
                    Consultar con: `SELECT DISTINCT id_segmento_promocion_detalle, id_promocion, fecha_inicio FROM sch_promocion.trx_ejecucion_segmento WHERE id_promocion IN (41,42,43) ORDER BY id_segmento_promocion_detalle`

                    ## Envelope de respuesta
                    Todos los endpoints retornan `ApiResponse<T>`:
                    ```json
                    { "data": [...], "success": true, "message": null }
                    ```
                    En caso de error:
                    ```json
                    { "error": "descripción del error" }
                    ```
                    """;

                return Task.CompletedTask;
            });
        });

        return services;
    }
}
