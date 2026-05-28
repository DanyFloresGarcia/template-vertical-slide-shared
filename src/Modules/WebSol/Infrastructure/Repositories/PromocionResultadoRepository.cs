using System.Data;
using Dapper;
using Microsoft.Extensions.Options;
using Shared.Abstractions.Models;
using WebSol.Features.GetPromocionResultado;
using WebSol.Infrastructure.Database;

namespace WebSol.Infrastructure.Repositories;

public class PromocionResultadoRepository
{
    private readonly IWebSolConnectionFactory _connectionFactory;
    private readonly SpSchemaOptions _schema;

    public PromocionResultadoRepository(
        IWebSolConnectionFactory connectionFactory,
        IOptions<SpSchemaOptions> schemaOptions)
    {
        _connectionFactory = connectionFactory;
        _schema = schemaOptions.Value;
    }

    public virtual async Task<List<PromocionResultadoItem>> GetPromocionResultadoAsync(PromocionResultadoQuery query)
    {
        await using var connection = await _connectionFactory.CreatePromotionResultadoAsync();

        var parameters = new DynamicParameters();
        parameters.Add("@IdPromocion", query.IdPromocion);
        parameters.Add("@IdSegmento", query.IdSegmento);
        parameters.Add("@IdDetalle", query.IdDetalle ?? -1);
        parameters.Add("@Tarjeta", query.Tarjeta ?? "");
        parameters.Add("@Nombres", query.Nombres ?? "");
        parameters.Add("@Ejecutivo", query.Ejecutivo ?? -1);

        var result = await connection.QueryAsync<PromocionResultadoItem>(
            $"{_schema.Ganadores}.usp_reporte_promociones_mixtas_resultado",
            parameters,
            commandType: CommandType.StoredProcedure);

        // Deduplicate: SP GROUP BY fan-out produces dupes when player has multiple ejecutivos
        return result
            .GroupBy(r => r.IdJugadorOrigen)
            .Select(g => g.First())
            .ToList();
    }
}
