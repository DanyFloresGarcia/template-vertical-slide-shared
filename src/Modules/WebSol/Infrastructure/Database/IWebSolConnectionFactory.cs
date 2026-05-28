using System.Data.Common;

namespace WebSol.Infrastructure.Database;

public interface IWebSolConnectionFactory
{
    Task<DbConnection> CreatePromotionAsync(CancellationToken ct = default);
    Task<DbConnection> CreatePromotionResultadoAsync(CancellationToken ct = default);
}
