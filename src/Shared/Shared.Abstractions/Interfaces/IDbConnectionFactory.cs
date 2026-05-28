
using System.Data.Common;
using Shared.Abstractions.Models;

namespace Shared.Abstractions.Interfaces;

public interface IDbConnectionFactory
{
    Task<DbConnection> CreateConnectionAsync(DatabaseType dbType);
}