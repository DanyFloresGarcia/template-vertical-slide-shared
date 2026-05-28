namespace Shared.Abstractions.Interfaces;
public interface ISecretsService
{
    Task<string> GetSecretDatabaseAsync(string secretName);
    Task<string> GetConnectionStringAsync(string secretName, string connectionKey);
    Task<Dictionary<string, string>> GetKeyValuePairsAsync(string secretName);
}