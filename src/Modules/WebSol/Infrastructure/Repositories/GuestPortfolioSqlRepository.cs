
using System.Data;
using Domain.Entities.GuestPortfolio;
using Shared.Abstractions.Interfaces;
using Features.IngestData.Dtos;
using Dapper;
using Shared.Abstractions.Models;

namespace Infrastructure.Repositories
{
    public class GuestPortfolioSqlRepository : IGuestPortfolioRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;
        public GuestPortfolioSqlRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }
        public async Task<List<string>> GetPortfolioAsync()
        {
            using var conn = await _connectionFactory.CreateConnectionAsync(DatabaseType.EtlExecutive);

            var result = await conn.QueryAsync<string>(
                "SELECT DISTINCT cartera FROM sch_audiencia.tt_invt_invitado_cartera"
            );

            return result.ToList();
        }

         public async Task UpsertGuestPortfoliosAsync(
            List<GuestPortfolioDto> data,
            Dictionary<string, int> diccionario)
        {
            using var conn = await _connectionFactory.CreateConnectionAsync(DatabaseType.EtlExecutive);

            var sql = @"
                MERGE [sch_audiencia].[tt_invt_invitado_cartera] AS target
                USING (
                    SELECT 
                        @IdOnline AS id_jugador_online,
                        @IdUnificado AS id_jugador_unificado,
                        @Codigo AS codigo_ejecutivo,
                        @Nombre AS nombre_ejecutivo
                ) AS source
                ON target.id_jugador_online = source.id_jugador_online

                WHEN MATCHED AND target.codigo_ejecutivo <> source.codigo_ejecutivo THEN
                    UPDATE SET 
                        codigo_ejecutivo = source.codigo_ejecutivo,
                        nombre_ejecutivo = source.nombre_ejecutivo

                WHEN NOT MATCHED THEN
                    INSERT (
                        id_jugador_online,
                        id_jugador_unificado,
                        codigo_ejecutivo,
                        nombre_ejecutivo
                    )
                    VALUES (
                        source.id_jugador_online,
                        source.id_jugador_unificado,
                        source.codigo_ejecutivo,
                        source.nombre_ejecutivo
                    );
            ";

            var parametros = data.Select(item => new
            {
                IdOnline = item.IdPlayerOnline,
                IdUnificado = (object?)item.IdPlayerUnified ?? DBNull.Value,
                Codigo = diccionario[item.Portfolio],
                Nombre = item.Portfolio
            });

            await conn.ExecuteAsync(sql, parametros);
        }

         
    }
}
