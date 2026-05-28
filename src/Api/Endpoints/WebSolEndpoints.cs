using Api.Common;
using WebSol.Features.GetEtiquetasInvitado;
using WebSol.Features.GetLoteriaAcumulacion;
using WebSol.Features.GetSorteoAcumulacion;
using WebSol.Features.GetPromocionResultado;
using WebSol.Features.GetPuntosInvitado;
using WebSol.Features.ListarEjecutivosCartera;

namespace Api.Endpoints;

public static class WebSolEndpoints
{
    public static void MapWebSolEndpoints(this WebApplication app)
    {
        // ── Cartera endpoints ──
        var cartera = app.MapGroup("/api/websol")
            .WithTags("WebSol Cartera");

        cartera.MapGet("/ejecutivos-cartera", async (ListarEjecutivosCarteraHandler handler, CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new ListarEjecutivosCarteraQuery(), ct);
            return ApiResults.From(result);
        })
        .WithName("GetEjecutivosCartera")
        .WithSummary("Lista ejecutivos activos de cartera")
        .WithDescription("Retorna todos los ejecutivos activos con codigo_ejecutivo IS NOT NULL, ordenados por nombre ASC.")
        .Produces<ApiResponse<List<EjecutivoDto>>>(200);

        // ── Invitados endpoints (feature-gated) ──
        var enableEtiquetas = app.Configuration.GetValue<bool>("Features:EnableEtiquetasInvitado", defaultValue: false);
        var enablePuntos = app.Configuration.GetValue<bool>("Features:EnablePuntosInvitado", defaultValue: false);

        if (enableEtiquetas || enablePuntos)
        {
            var invitados = app.MapGroup("/api/websol")
                .WithTags("WebSol Invitados");

            if (enableEtiquetas)
            {
                invitados.MapGet("/invitados/{id:int}/etiquetas", async (
                    int id,
                    GetEtiquetasInvitadoHandler handler,
                    CancellationToken ct) =>
                {
                    if (id < 0)
                        return Results.BadRequest(new ErrorResponse("El parámetro 'id' debe ser mayor o igual a 0."));
                    var result = await handler.HandleAsync(new GetEtiquetasInvitadoQuery(id), ct);
                    return ApiResults.From(result);
                })
                .WithName("GetEtiquetasInvitado")
                .WithSummary("Etiquetas de promociones por invitado")
                .WithDescription("Proxy hacia api-promociones-web. Retorna etiquetas activas de promociones para el invitado dado.")
                .Produces<ApiResponse<EtiquetasInvitadoResponse>>(200)
                .Produces<ErrorResponse>(400)
                .Produces<ErrorResponse>(502);
            }

            if (enablePuntos)
            {
                invitados.MapGet("/invitados/{id:int}/puntos", async (
                    int id,
                    DateOnly? startDate,
                    DateOnly? endDate,
                    GetPuntosInvitadoHandler handler,
                    CancellationToken ct) =>
                {
                    if (id < 0)
                        return Results.BadRequest(new ErrorResponse("El parámetro 'id' debe ser mayor o igual a 0."));
                    if (startDate.HasValue && endDate.HasValue && (endDate.Value.DayNumber - startDate.Value.DayNumber) > 31)
                        return Results.BadRequest(new ErrorResponse("El rango de fechas no puede ser mayor a 31 días."));

                    var result = await handler.HandleAsync(new GetPuntosInvitadoQuery(id, startDate, endDate), ct);
                    return ApiResults.From(result);
                })
                .WithName("GetPuntosInvitado")
                .WithSummary("Puntos físicos del invitado por rango de fechas")
                .WithDescription(
                    """
                    Proxy hacia upstream `staging/points` (AWS API Gateway externo).

                    ## Parámetros
                    - **id** (route, requerido): identificador COL del jugador. Debe ser >= 0.
                    - **startDate** (opcional): fecha inicio `yyyy-MM-dd`. Máximo 31 días desde endDate.
                    - **endDate** (opcional): fecha fin `yyyy-MM-dd`.

                    ## Errores
                    - 400: id < 0, o rango de fechas > 31 días.
                    - 404: id no es int (route constraint).
                    - 502: upstream no disponible (timeout/network/4xx-5xx).

                    ## Ejemplo
                    `GET /api/websol/invitados/3563/puntos?startDate=2026-04-09&endDate=2026-05-09`
                    """)
                .Produces<ApiResponse<PuntosInvitadoResponse>>(200)
                .Produces<ErrorResponse>(400)
                .Produces<ErrorResponse>(502);
            }
        }

        var reportes = app.MapGroup("/api/reportes")
            .WithTags("Reportes MillionCity");

        // ── Reporte A: Lotería Acumulación ──
        reportes.MapGet("/loteria/acumulacion", async (
            int? idDetalle,
            string? tarjeta,
            string? documento,
            string? nombres,
            int? ejecutivo,
            GetLoteriaAcumulacionHandler handler,
            CancellationToken ct) =>
        {
            if (idDetalle is null)
                return Results.BadRequest(new ErrorResponse("El parámetro 'idDetalle' es requerido."));
            var query = new LoteriaAcumulacionQuery(idDetalle.Value, tarjeta, documento, nombres, ejecutivo);
            var result = await handler.HandleAsync(query, ct);
            return ApiResults.From(result);
        })
        .WithName("GetLoteriaAcumulacion")
        .WithSummary("Reporte de acumulación de lotería MillonCity")
        .WithDescription(
            """
            Retorna el ranking de acumulación de tickets/cartillas para la lotería MillonCity.

            ## Origen de datos
            - **BD:** bd_promocion_ejecucion (QA: DEMETER_QA / Prod: PROMOTION)
            - **SP:** `sch_proyeccion.usp_reporte_loteria_acumulacion`
            - **Params fijos (no expuestos):** @IdPromocion='42,43', @IdSegmento='41,42', @TieneOpciones=-1
            - **Límite:** TOP 1000 rows, ordenado por FechaInicio ASC, FaltanPuntos DESC

            ## Parámetros
            - **idDetalle** (requerido): ID del segmento/fecha de la promoción. Corresponde a `id_segmento_promocion_detalle` en tabla `sch_promocion.trx_ejecucion_segmento`. Valores válidos de ejemplo: 1153 (Ene 2026), 1158 (Feb), 1163 (Mar), 1169 (Abr), 1174 (May).
            - **tarjeta**: Número de tarjeta exacto del jugador (ej: 80065346)
            - **documento**: Documento de identidad exacto (ej: 12345678)
            - **nombres**: Búsqueda parcial por nombres y apellidos (LIKE '%valor%')
            - **ejecutivo**: ID del ejecutivo. -1=todos (default), 0=sin ejecutivo asignado, otro valor=filtrar por ese ejecutivo

            ## Response
            Envelope `ApiResponse<List<LoteriaAcumulacionItem>>` con campos: Posicion (siempre 0), Tarjeta, Documento, Alias, Nombres, Puntos (tickets ganados), FaltanPuntos (tickets por llenar), Premio (siempre 0), FechaInicio, IdJugadorOrigen, IdEjecutivo, NombreEjecutivo.

            ## Ejemplo
            `GET /api/reportes/loteria/acumulacion?idDetalle=1153`

            ## Migrado desde
            WebSol PHP: `PromocionMillonCityLoteria.php` → conexión `appprod_ejecucion`
            """)
        .Produces<ApiResponse<List<LoteriaAcumulacionItem>>>(200)
        .Produces<ErrorResponse>(400);

        // ── Reporte B: Sorteo Acumulación ──
        reportes.MapGet("/sorteo/acumulacion", async (
            int? idDetalle,
            string? tarjeta,
            string? documento,
            string? nombres,
            int? tieneOpciones,
            int? ejecutivo,
            GetSorteoAcumulacionHandler handler,
            CancellationToken ct) =>
        {
            if (idDetalle is null)
                return Results.BadRequest(new ErrorResponse("El parámetro 'idDetalle' es requerido."));
            var query = new SorteoAcumulacionQuery(idDetalle.Value, tarjeta, documento, nombres, tieneOpciones, ejecutivo);
            var result = await handler.HandleAsync(query, ct);
            return ApiResults.From(result);
        })
        .WithName("GetSorteoAcumulacion")
        .WithSummary("Reporte de acumulación de sorteo MillonCity")
        .WithDescription(
            """
            Retorna el ranking de acumulación de opciones/puntos para el sorteo MillonCity.

            ## Origen de datos
            - **BD:** bd_promocion_ejecucion (QA: DEMETER_QA / Prod: PROMOTION)
            - **SP:** `sch_proyeccion.usp_reporte_torneo_ranking`
            - **Params fijos (no expuestos):** @IdPromocion=41, @IdSegmento=40
            - **Límite:** TOP varía según tipo_promocion: 1000 (tipo 1), 150 (tipo 2), sin límite (tipo 3)

            ## Parámetros
            - **idDetalle** (requerido): ID del segmento/fecha del sorteo. Corresponde a `id_segmento_promocion_detalle`. Valores válidos de ejemplo: 1150-1173 (distintas fechas de sorteo de promoción 41).
            - **tarjeta**: Número de tarjeta exacto del jugador (ej: 80065346)
            - **documento**: Documento de identidad exacto (ej: 12345678)
            - **nombres**: Búsqueda parcial por nombres y apellidos (LIKE '%valor%')
            - **tieneOpciones**: Filtro de opciones canjeadas. 1=Todos, 2=Con opciones (default), 3=Sin opciones
            - **ejecutivo**: ID del ejecutivo. -1=todos (default), 0=sin ejecutivo asignado, otro valor=filtrar por ese ejecutivo

            ## Response
            Envelope `ApiResponse<List<SorteoAcumulacionItem>>` con campos: Posicion, Tarjeta, Documento, Alias, Nombres, Puntos, FaltanPuntos, Premio, FechaInicio, IdJugadorOrigen, IdEjecutivo, NombreEjecutivo.

            ## Ejemplo
            `GET /api/reportes/sorteo/acumulacion?idDetalle=1150`
            `GET /api/reportes/sorteo/acumulacion?idDetalle=1150&tieneOpciones=1&ejecutivo=0`

            ## Migrado desde
            WebSol PHP: `PromocionMillonCitySorteo.php` → conexión `appqa_ejecucion`
            """)
        .Produces<ApiResponse<List<SorteoAcumulacionItem>>>(200)
        .Produces<ErrorResponse>(400);

        // ── Reporte C: Sorteo Resultado ──
        reportes.MapGet("/sorteo/resultado", async (
            int? idDetalle,
            string? tarjeta,
            string? nombres,
            int? ejecutivo,
            GetPromocionResultadoHandler handler,
            CancellationToken ct) =>
        {
            var query = new PromocionResultadoQuery("41", "40", idDetalle, tarjeta, nombres, ejecutivo);
            var result = await handler.HandleAsync(query, ct);
            return ApiResults.From(result);
        })
        .WithName("GetSorteoResultado")
        .WithSummary("Resultado de ganadores del sorteo MillonCity")
        .WithDescription(
            """
            Retorna la lista de ganadores del sorteo MillonCity con premios asignados.

            ## Origen de datos
            - **BD:** bd_promocion_resultado (QA: DEMETER_QA / Prod: PROMOTION)
            - **SP:** `sch_ganadores.usp_reporte_promociones_mixtas_resultado`
            - **Params fijos (no expuestos):** @IdPromocion='41', @IdSegmento='40'
            - SP compartido con endpoint de Lotería Resultado (solo cambian IdPromocion e IdSegmento)

            ## Parámetros (todos opcionales)
            - **idDetalle**: ID del segmento/fecha. Default -1 (todos los sorteos)
            - **tarjeta**: Número de tarjeta exacto del jugador (ej: 80065346)
            - **nombres**: Búsqueda parcial por nombres y apellidos (LIKE '%valor%')
            - **ejecutivo**: ID del ejecutivo. -1=todos (default), 0=sin ejecutivo asignado

            ## Response
            Envelope `ApiResponse<List<PromocionResultadoItem>>` con campos: Posicion (ROW_NUMBER), Bloque ('RANKING DIAMANTE' o nombre_sorteo), Puesto, Cuenta (tarjeta), IdJugadorOrigen, Alias, Nombres, Premio (monto en moneda local), MonedaPremio (PEN/USD), FechaSorteo (dd-MM-yyyy), NombreEjecutivo.

            ## Ejemplo
            `GET /api/reportes/sorteo/resultado` (todos los ganadores)
            `GET /api/reportes/sorteo/resultado?nombres=HAIDE&ejecutivo=1`

            ## Migrado desde
            WebSol PHP: `PromocionMillonCitySorteoResultado.php` → conexión `appqa_resultado`
            """)
        .Produces<ApiResponse<List<PromocionResultadoItem>>>(200)
        .Produces<ErrorResponse>(400);

        // ── Reporte D: Lotería Resultado ──
        reportes.MapGet("/loteria/resultado", async (
            int? idDetalle,
            string? tarjeta,
            string? nombres,
            int? ejecutivo,
            GetPromocionResultadoHandler handler,
            CancellationToken ct) =>
        {
            var query = new PromocionResultadoQuery("42,43", "41,42", idDetalle, tarjeta, nombres, ejecutivo);
            var result = await handler.HandleAsync(query, ct);
            return ApiResults.From(result);
        })
        .WithName("GetLoteriaResultado")
        .WithSummary("Resultado de ganadores de lotería MillonCity")
        .WithDescription(
            """
            Retorna la lista de ganadores de la lotería MillonCity con premios asignados.

            ## Origen de datos
            - **BD:** bd_promocion_resultado (QA: DEMETER_QA / Prod: PROMOTION)
            - **SP:** `sch_ganadores.usp_reporte_promociones_mixtas_resultado`
            - **Params fijos (no expuestos):** @IdPromocion='42,43', @IdSegmento='41,42'
            - Mismo SP que Sorteo Resultado, solo cambian los params fijos

            ## Parámetros (todos opcionales)
            - **idDetalle**: ID del segmento/fecha. Default -1 (todas las loterías)
            - **tarjeta**: Número de tarjeta exacto del jugador (ej: 80065346)
            - **nombres**: Búsqueda parcial por nombres y apellidos (LIKE '%valor%')
            - **ejecutivo**: ID del ejecutivo. -1=todos (default), 0=sin ejecutivo asignado

            ## Response
            Envelope `ApiResponse<List<PromocionResultadoItem>>` con campos: Posicion, Bloque, Puesto, Cuenta, IdJugadorOrigen, Alias, Nombres, Premio, MonedaPremio, FechaSorteo, NombreEjecutivo.

            ## Ejemplo
            `GET /api/reportes/loteria/resultado` (todos los ganadores)
            `GET /api/reportes/loteria/resultado?tarjeta=80065346`

            ## Migrado desde
            WebSol PHP: `PromocionMillonCityLoteriaResultado.php` → conexión `appqa_resultado`
            """)
        .Produces<ApiResponse<List<PromocionResultadoItem>>>(200)
        .Produces<ErrorResponse>(400);
    }
}
