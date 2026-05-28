using Google.Cloud.Firestore;
using System.Text.Json;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;

namespace Shared.Providers.Firestore;

public class FirestoreDbFactory : IFirestoreDbFactory
{
    private readonly ISecretsService _secretsService;

    public FirestoreDbFactory(ISecretsService secretsService)
    {
        _secretsService = secretsService;
    }

    public async Task<FirestoreDb> CreateAsync(DatabaseType dbType)
    {
        var secretName = dbType switch
        {
            DatabaseType.EtlExecutive => Environment.GetEnvironmentVariable("FS_ETL_EXECUTIVE_SECRET_NAME"),
            _ => throw new Exception("DatabaseType no soportado")
        };

        if (string.IsNullOrEmpty(secretName))
            throw new Exception($"Secret no configurado para {dbType}");

        var secretJson = await _secretsService.GetSecretDatabaseAsync(secretName);

        var json = JsonDocument.Parse(secretJson);
        var projectId = json.RootElement.GetProperty("project_id").GetString();

        var firestore = new FirestoreDbBuilder
        {
            ProjectId = projectId,
            JsonCredentials = secretJson
        }.Build();

        return firestore;
    }
}
