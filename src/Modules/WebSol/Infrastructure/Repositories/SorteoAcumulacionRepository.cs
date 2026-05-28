using System.Data;
using Dapper;
using Microsoft.Extensions.Options;
using Shared.Abstractions.Models;
using WebSol.Features.GetSorteoAcumulacion;
using WebSol.Infrastructure.Database;

namespace WebSol.Infrastructure.Repositories;

public class SorteoAcumulacionRepository
{
    private readonly IWebSolConnectionFactory _connectionFactory;
    private readonly SpSchemaOptions _schema;

    public SorteoAcumulacionRepository(
        IWebSolConnectionFactory connectionFactory,
        IOptions<SpSchemaOptions> schemaOptions)
    {
        _connectionFactory = connectionFactory;
        _schema = schemaOptions.Value;
    }

    public virtual async Task<List<SorteoAcumulacionItem>> GetSorteoAcumulacionAsync(SorteoAcumulacionQuery query)
    {
        await using var connection = await _connectionFactory.CreatePromotionAsync();

        var parameters = new DynamicParameters();
        parameters.Add("@IdPromocion", 41);
        parameters.Add("@IdSegmento", 40);
        parameters.Add("@IdDetalle", query.IdDetalle);
        parameters.Add("@Tarjeta", query.Tarjeta ?? "");
        parameters.Add("@Documento", query.Documento ?? "");
        parameters.Add("@Nombres", query.Nombres ?? "");
        parameters.Add("@TieneOpciones", query.TieneOpciones ?? 2);
        parameters.Add("@Ejecutivo", query.Ejecutivo ?? -1);

        var result = await connection.QueryAsync<SorteoAcumulacionItem>(
            $"{_schema.Proyeccion}.usp_reporte_torneo_ranking",
            parameters,
            commandType: CommandType.StoredProcedure);

        return result.ToList();
    }
}
