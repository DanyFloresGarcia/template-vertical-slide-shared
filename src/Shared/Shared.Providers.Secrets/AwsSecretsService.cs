
using Shared.Abstractions.Interfaces;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using System.Text.Json;

namespace Shared.Providers.Secrets; 

public class AwsSecretsService : ISecretsService
{
    private readonly IAmazonSecretsManager _secretsManagerClient;

    public AwsSecretsService(IAmazonSecretsManager secretsManagerClient)
    {
        _secretsManagerClient = secretsManagerClient ?? throw new ArgumentNullException(nameof(secretsManagerClient));
    }
    public async Task<string> GetSecretDatabaseAsync(string secretName)
    {
        if (string.IsNullOrWhiteSpace(secretName))
            throw new ArgumentException("Secret name cannot be null or empty", nameof(secretName));

        try
        {
            var secretString = await FetchSecretStringAsync(secretName);

            var config = JsonSerializer.Deserialize<SqlSecretConfig>(
                secretString,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (config == null)
                throw new InvalidOperationException("Secret SQL no tiene formato válido");

            return $"Server={config.Server};Database={config.Database};User Id={config.User};Password={config.Password};TrustServerCertificate=True;";
        }
        catch (ResourceNotFoundException ex)
        {
            throw new InvalidOperationException($"Secret '{secretName}' not found in AWS Secrets Manager", ex);
        }
        catch (AmazonSecretsManagerException ex)
        {
            throw new InvalidOperationException($"Error retrieving secret '{secretName}' from AWS Secrets Manager: {ex.Message}", ex);
        }
    }

    public async Task<string> GetConnectionStringAsync(string secretName, string connectionKey)
    {
        if (string.IsNullOrWhiteSpace(secretName))
            throw new ArgumentException("Secret name cannot be null or empty", nameof(secretName));
        if (string.IsNullOrWhiteSpace(connectionKey))
            throw new ArgumentException("Connection key cannot be null or empty", nameof(connectionKey));

        try
        {
            var secretString = await FetchSecretStringAsync(secretName);

            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(secretString)
                ?? throw new InvalidOperationException("Secret no tiene formato JSON válido");

            if (!dict.TryGetValue(connectionKey, out var connectionString))
                throw new InvalidOperationException($"Key '{connectionKey}' not found in secret '{secretName}'");

            return connectionString;
        }
        catch (ResourceNotFoundException ex)
        {
            throw new InvalidOperationException($"Secret '{secretName}' not found in AWS Secrets Manager", ex);
        }
        catch (AmazonSecretsManagerException ex)
        {
            throw new InvalidOperationException($"Error retrieving secret '{secretName}' from AWS Secrets Manager: {ex.Message}", ex);
        }
    }

    public async Task<Dictionary<string, string>> GetKeyValuePairsAsync(string secretName)
    {
        if (string.IsNullOrWhiteSpace(secretName))
            throw new ArgumentException("Secret name cannot be null or empty", nameof(secretName));

        try
        {
            var secretString = await FetchSecretStringAsync(secretName);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(
                secretString,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException($"Secret '{secretName}' no tiene formato JSON key-value válido");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Secret '{secretName}' no tiene formato JSON key-value válido", ex);
        }
        catch (ResourceNotFoundException ex)
        {
            throw new InvalidOperationException($"Secret '{secretName}' not found in AWS Secrets Manager", ex);
        }
        catch (AmazonSecretsManagerException ex)
        {
            throw new InvalidOperationException($"Error retrieving secret '{secretName}' from AWS Secrets Manager: {ex.Message}", ex);
        }
    }

    private async Task<string> FetchSecretStringAsync(string secretName)
    {
        var response = await _secretsManagerClient.GetSecretValueAsync(new GetSecretValueRequest { SecretId = secretName });
        return response.SecretString ?? Convert.ToBase64String(response.SecretBinary.ToArray());
    }
}