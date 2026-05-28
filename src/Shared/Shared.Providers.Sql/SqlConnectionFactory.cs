using System.Data.Common;
using Microsoft.Data.SqlClient;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;

namespace Shared.Providers.Sql;

public class SqlConnectionFactory : IDbConnectionFactory
{
    private readonly ISecretsService _secretsService;

    public SqlConnectionFactory(ISecretsService secretsService)
    {
        _secretsService = secretsService;
    }

    public async Task<DbConnection> CreateConnectionAsync(DatabaseType dbType)
    {
        var secretName = dbType switch
        {
            DatabaseType.EtlExecutive => Environment.GetEnvironmentVariable("DB_ETL_EXECUTIVE_SECRET_NAME"),
            DatabaseType.Reporting    => Environment.GetEnvironmentVariable("DB_REPORTING_SECRET_NAME"),
            _ => throw new InvalidOperationException($"DatabaseType no soportado: {dbType}")
        };

        if (string.IsNullOrEmpty(secretName))
            throw new InvalidOperationException($"Env var no configurada para {dbType}");

        var connectionString = await _secretsService.GetSecretDatabaseAsync(secretName);
        return new SqlConnection(connectionString);
    }
}
