using Amazon;
using Amazon.SecretsManager;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Shared.Providers.Secrets;

namespace Shared.IntegrationTests;

/// <summary>
/// Requiere: aws configure con account 426985588491 y acceso de red a us-west-2.
/// Ejecutar con: dotnet test --filter Category=Integration-AWS
/// </summary>
[Trait("Category", "Integration")]
[Trait("Category", "Integration-AWS")]
public class AwsSecretsManagerIntegrationTests
{
    private const string SecretArn =
        "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu";

    private static AwsSecretsService CreateService() =>
        new(new AmazonSecretsManagerClient(RegionEndpoint.USWest2));

    [Fact]
    public async Task GetConnectionStringAsync_ReturnsPromotionDb_FromRealSecretsManager()
    {
        var sut = CreateService();

        var connStr = await sut.GetConnectionStringAsync(SecretArn, "CONNECTION_PROMOTION_DB");

        connStr.Should().NotBeNullOrEmpty();
        connStr.Should().Contain("Server=");
        connStr.Should().Contain("Database=");
    }

    [Fact]
    public async Task GetConnectionStringAsync_ReturnsPromotionResultadoDb_FromRealSecretsManager()
    {
        var sut = CreateService();

        var connStr = await sut.GetConnectionStringAsync(SecretArn, "CONNECTION_PROMOTION_RESULTADO_DB");

        connStr.Should().NotBeNullOrEmpty();
        connStr.Should().Contain("Server=");
        connStr.Should().Contain("Database=");
    }

    [Fact]
    public async Task SqlConnection_Opens_WithPromotionDbCredentials()
    {
        var sut = CreateService();
        var connStr = await sut.GetConnectionStringAsync(SecretArn, "CONNECTION_PROMOTION_DB");

        using var conn = new SqlConnection(connStr);
        await conn.OpenAsync();

        conn.State.Should().Be(System.Data.ConnectionState.Open);
    }

    [Fact]
    public async Task SqlConnection_Opens_WithPromotionResultadoDbCredentials()
    {
        var sut = CreateService();
        var connStr = await sut.GetConnectionStringAsync(SecretArn, "CONNECTION_PROMOTION_RESULTADO_DB");

        using var conn = new SqlConnection(connStr);
        await conn.OpenAsync();

        conn.State.Should().Be(System.Data.ConnectionState.Open);
    }

    [Fact]
    public async Task FullPipeline_SecretToSqlConnection_BothDatabasesReachable()
    {
        var sut = CreateService();

        var promotionConn = await sut.GetConnectionStringAsync(SecretArn, "CONNECTION_PROMOTION_DB");
        var resultadoConn = await sut.GetConnectionStringAsync(SecretArn, "CONNECTION_PROMOTION_RESULTADO_DB");

        using var conn1 = new SqlConnection(promotionConn);
        using var conn2 = new SqlConnection(resultadoConn);

        await conn1.OpenAsync();
        await conn2.OpenAsync();

        conn1.State.Should().Be(System.Data.ConnectionState.Open);
        conn2.State.Should().Be(System.Data.ConnectionState.Open);
    }

    // --- Failure scenarios ---

    [Fact]
    public async Task GetConnectionStringAsync_ThrowsInvalidOperation_WhenSecretArnNotFound()
    {
        var sut = CreateService();
        const string fakeArn = "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-does-not-exist-xxxxx";

        var act = async () => await sut.GetConnectionStringAsync(fakeArn, "CONNECTION_PROMOTION_DB");

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*not found*");
    }

    [Fact]
    public async Task GetConnectionStringAsync_ThrowsInvalidOperation_WhenKeyNotFoundInSecret()
    {
        var sut = CreateService();

        var act = async () => await sut.GetConnectionStringAsync(SecretArn, "CONNECTION_KEY_DOES_NOT_EXIST");

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*CONNECTION_KEY_DOES_NOT_EXIST*");
    }
}
