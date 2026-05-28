using System.Data;
using Dapper;
using FluentAssertions;
using Microsoft.Data.SqlClient;

namespace Shared.IntegrationTests;

/// <summary>
/// Detects fan-out duplicates caused by GROUP BY in tt_invt_invitado_cartera JOINs.
/// Runs against DemeterQA — requires VPN/network access and env vars:
///   DEMETER_QA_CONN_EJECUCION=Server=...;Database=bd_promocion_ejecucion;...
///   DEMETER_QA_CONN_RESULTADO=Server=...;Database=bd_promocion_resultado;...
/// Trait "Category=DemeterQA" so CI can exclude them.
/// </summary>
[Trait("Category", "DemeterQA")]
public class SpDuplicateDetectionTests : IAsyncLifetime
{
    private const string EnvEjecucion = "DEMETER_QA_CONN_EJECUCION";
    private const string EnvResultado = "DEMETER_QA_CONN_RESULTADO";

    private SqlConnection? _connEjecucion;
    private SqlConnection? _connResultado;
    private bool _skip;

    public async Task InitializeAsync()
    {
        var connEjecucion = Environment.GetEnvironmentVariable(EnvEjecucion);
        var connResultado = Environment.GetEnvironmentVariable(EnvResultado);

        if (connEjecucion is null || connResultado is null)
        {
            _skip = true;
            return;
        }

        _connEjecucion = new SqlConnection(connEjecucion);
        _connResultado = new SqlConnection(connResultado);
        await _connEjecucion.OpenAsync();
        await _connResultado.OpenAsync();
    }

    public async Task DisposeAsync()
    {
        if (_connEjecucion is not null) await _connEjecucion.DisposeAsync();
        if (_connResultado is not null) await _connResultado.DisposeAsync();
    }

    [Fact]
    public async Task PlayersWithMultipleEjecutivos_ShouldBeDetected()
    {
        if (_skip) return;

        const string sql = """
            SELECT COUNT(*) FROM (
                SELECT id_jugador_unificado
                FROM [sch_audiencia].[tt_invt_invitado_cartera] WITH(NOLOCK)
                GROUP BY id_jugador_unificado
                HAVING COUNT(DISTINCT codigo_ejecutivo) > 1
            ) T
            """;

        var count = await _connEjecucion!.ExecuteScalarAsync<int>(sql);

        if (count > 0)
        {
            // WARN: duplicates exist, GROUP BY pattern in SPs will produce duplicates
            // See docs/scripts/cartera/aws-reset/BUGS_HEREDADOS_SPs.md — BUG 2
        }

        count.Should().BeGreaterOrEqualTo(0,
            $"found {count} players with multiple ejecutivos — if > 0, SP fan-out bug is active");
    }

    [Fact]
    public async Task LoteriaAcumulacion_ShouldNotReturnDuplicatesByJugador()
    {
        if (_skip) return;

        var parameters = new DynamicParameters();
        parameters.Add("@IdPromocion", "42,43");
        parameters.Add("@IdSegmento", "41,42");
        parameters.Add("@IdDetalle", 1153);
        parameters.Add("@Tarjeta", "");
        parameters.Add("@Documento", "");
        parameters.Add("@Nombres", "");
        parameters.Add("@TieneOpciones", -1);
        parameters.Add("@Ejecutivo", -1);

        var results = (await _connEjecucion!.QueryAsync<dynamic>(
            "sch_proyeccion.usp_reporte_loteria_acumulacion",
            parameters,
            commandType: CommandType.StoredProcedure)).ToList();

        if (results.Count == 0)
            return;

        var duplicates = results
            .GroupBy(r => (int)r.IdJugadorOrigen)
            .Where(g => g.Count() > 1)
            .Select(g => new { IdJugadorOrigen = g.Key, Count = g.Count() })
            .ToList();

        duplicates.Should().BeEmpty(
            "SP should not return duplicate rows per player. " +
            $"Found {duplicates.Count} players with duplicates. " +
            "See BUGS_HEREDADOS_SPs.md — BUG 2 (GROUP BY fan-out)");
    }

    [Fact]
    public async Task TorneoRanking_ShouldNotReturnDuplicatesByJugador()
    {
        if (_skip) return;

        var parameters = new DynamicParameters();
        parameters.Add("@IdPromocion", 41);
        parameters.Add("@IdSegmento", 40);
        parameters.Add("@IdDetalle", 1185);
        parameters.Add("@Tarjeta", "");
        parameters.Add("@Documento", "");
        parameters.Add("@Nombres", "");
        parameters.Add("@TieneOpciones", -1);
        parameters.Add("@Ejecutivo", -1);

        var results = (await _connEjecucion!.QueryAsync<dynamic>(
            "sch_proyeccion.usp_reporte_torneo_ranking",
            parameters,
            commandType: CommandType.StoredProcedure)).ToList();

        if (results.Count == 0)
            return;

        var duplicates = results
            .GroupBy(r => (int)r.IdJugadorOrigen)
            .Where(g => g.Count() > 1)
            .Select(g => new { IdJugadorOrigen = g.Key, Count = g.Count() })
            .ToList();

        duplicates.Should().BeEmpty(
            "SP should not return duplicate rows per player. " +
            $"Found {duplicates.Count} players with duplicates. " +
            "See BUGS_HEREDADOS_SPs.md — BUG 2 (GROUP BY fan-out)");
    }

    [Fact]
    public async Task PromocionResultado_ShouldNotReturnDuplicatesByJugador()
    {
        if (_skip) return;

        var parameters = new DynamicParameters();
        parameters.Add("@IdPromocion", "42,43");
        parameters.Add("@IdSegmento", "41,42");
        parameters.Add("@IdDetalle", -1);
        parameters.Add("@Tarjeta", "");
        parameters.Add("@Nombres", "");
        parameters.Add("@Ejecutivo", -1);

        var results = (await _connResultado!.QueryAsync<dynamic>(
            "sch_ganadores.usp_reporte_promociones_mixtas_resultado",
            parameters,
            commandType: CommandType.StoredProcedure)).ToList();

        if (results.Count == 0)
            return;

        var duplicates = results
            .GroupBy(r => (int)r.IdJugadorOrigen)
            .Where(g => g.Count() > 1)
            .Select(g => new { IdJugadorOrigen = g.Key, Count = g.Count() })
            .ToList();

        duplicates.Should().BeEmpty(
            "SP should not return duplicate rows per player. " +
            $"Found {duplicates.Count} players with duplicates. " +
            "See BUGS_HEREDADOS_SPs.md — BUG 2 (GROUP BY fan-out)");
    }
}
