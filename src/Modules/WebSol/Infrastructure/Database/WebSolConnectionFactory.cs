using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Shared.Abstractions.Interfaces;

namespace WebSol.Infrastructure.Database;

internal class WebSolConnectionFactory : IWebSolConnectionFactory
{
    private const string PromotionKey = "CONNECTION_PROMOTION_DB";
    private const string PromotionResultadoKey = "CONNECTION_PROMOTION_RESULTADO_DB";

    private readonly ISecretsService _secrets;
    private readonly WebSolDatabaseOptions _options;

    public WebSolConnectionFactory(ISecretsService secrets, IOptions<WebSolDatabaseOptions> options)
    {
        _secrets = secrets;
        _options = options.Value;
    }

    public Task<DbConnection> CreatePromotionAsync(CancellationToken ct = default) =>
        BuildAsync(_options.PromotionSecretName, PromotionKey, _options.PromotionLocalConnection, "Promotion");

    public Task<DbConnection> CreatePromotionResultadoAsync(CancellationToken ct = default) =>
        BuildAsync(_options.PromotionResultadoSecretName, PromotionResultadoKey, _options.PromotionResultadoLocalConnection, "PromotionResultado");

    private async Task<DbConnection> BuildAsync(string? secretName, string secretKey, string? local, string label)
    {
        var connStr = !string.IsNullOrEmpty(secretName)
            ? await _secrets.GetConnectionStringAsync(secretName, secretKey)
            : local ?? throw new InvalidOperationException(
                $"WebSol:{label}: configure PromotionSecretName or local connection.");
        return new SqlConnection(connStr);
    }
}
