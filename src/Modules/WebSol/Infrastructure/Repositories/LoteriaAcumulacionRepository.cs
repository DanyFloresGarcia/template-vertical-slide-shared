using System.Data;
using Dapper;
using Microsoft.Extensions.Options;
using Shared.Abstractions.Models;
using WebSol.Features.GetLoteriaAcumulacion;
using WebSol.Infrastructure.Database;

namespace WebSol.Infrastructure.Repositories;

public class LoteriaAcumulacionRepository
{
    private readonly IWebSolConnectionFactory _connectionFactory;
    private readonly SpSchemaOptions _schema;

    public LoteriaAcumulacionRepository(
        IWebSolConnectionFactory connectionFactory,
        IOptions<SpSchemaOptions> schemaOptions)
    {
        _connectionFactory = connectionFactory;
        _schema = schemaOptions.Value;
    }

    public virtual async Task<List<LoteriaAcumulacionItem>> GetLoteriaAcumulacionAsync(LoteriaAcumulacionQuery query)
    {
        await using var connection = await _connectionFactory.CreatePromotionAsync();

        var parameters = new DynamicParameters();
        parameters.Add("@IdPromocion", "42,43");
        parameters.Add("@IdSegmento", "41,42");
        parameters.Add("@IdDetalle", query.IdDetalle);
        parameters.Add("@Tarjeta", query.Tarjeta ?? "");
        parameters.Add("@Documento", query.Documento ?? "");
        parameters.Add("@Nombres", query.Nombres ?? "");
        parameters.Add("@TieneOpciones", -1);
        parameters.Add("@Ejecutivo", query.Ejecutivo ?? -1);

        var result = await connection.QueryAsync<LoteriaAcumulacionItem>(
            $"{_schema.Proyeccion}.usp_reporte_loteria_acumulacion",
            parameters,
            commandType: CommandType.StoredProcedure);

        return result.ToList();
    }
}
