using System.Data;
using Dapper;
using Microsoft.Extensions.Options;
using Shared.Abstractions.Models;
using WebSol.Features.ListarEjecutivosCartera;
using WebSol.Infrastructure.Database;

namespace WebSol.Infrastructure.Repositories;

public class EjecutivoCarteraRepository
{
    private readonly IWebSolConnectionFactory _connectionFactory;
    private readonly SpSchemaOptions _schema;

    public EjecutivoCarteraRepository(
        IWebSolConnectionFactory connectionFactory,
        IOptions<SpSchemaOptions> schemaOptions)
    {
        _connectionFactory = connectionFactory;
        _schema = schemaOptions.Value;
    }

    public virtual async Task<List<EjecutivoDto>> ListarEjecutivosAsync()
    {
        await using var connection = await _connectionFactory.CreatePromotionAsync();

        var result = await connection.QueryAsync<EjecutivoDto>(
            $"{_schema.Audiencia}.usp_listar_ejecutivos_cartera",
            commandType: CommandType.StoredProcedure);

        return result.ToList();
    }
}
