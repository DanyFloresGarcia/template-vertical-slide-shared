using Amazon;
using Amazon.SecretsManager;
using Xunit;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Shared.Providers.Secrets;
using System.Data;
using WebSol.Infrastructure.Database;

namespace WebSol.IntegrationTests;

/// <summary>
/// Deploy gate: requires aws configure with account 426985588491 and network access to us-west-2.
/// Run with: dotnet test --filter Category=Integration-AWS
/// </summary>
[Trait("Category", "Integration")]
[Trait("Category", "Integration-AWS")]
public class WebSolConnectionFactoryIntegrationTests
{
    private const string SecretArn =
        "arn:aws:secretsmanager:us-west-2:426985588491:secret:secret-col-satelite-api-integracion-GbwHQu";

    private static IWebSolConnectionFactory CreateFactory() =>
        new WebSolConnectionFactory(
            new AwsSecretsService(new AmazonSecretsManagerClient(RegionEndpoint.USWest2)),
            Options.Create(new WebSolDatabaseOptions
            {
                PromotionSecretName = SecretArn,
                PromotionResultadoSecretName = SecretArn
            }));

    [Fact]
    public async Task CreatePromotionAsync_OpensConnection()
    {
        var factory = CreateFactory();
        var conn = await factory.CreatePromotionAsync();

        await conn.OpenAsync();

        conn.State.Should().Be(ConnectionState.Open);
        await conn.CloseAsync();
    }

    [Fact]
    public async Task CreatePromotionResultadoAsync_OpensConnection()
    {
        var factory = CreateFactory();
        var conn = await factory.CreatePromotionResultadoAsync();

        await conn.OpenAsync();

        conn.State.Should().Be(ConnectionState.Open);
        await conn.CloseAsync();
    }

    [Fact]
    public async Task BothConnections_OpenSimultaneously()
    {
        var factory = CreateFactory();

        var conn1 = await factory.CreatePromotionAsync();
        var conn2 = await factory.CreatePromotionResultadoAsync();

        await conn1.OpenAsync();
        await conn2.OpenAsync();

        conn1.State.Should().Be(ConnectionState.Open);
        conn2.State.Should().Be(ConnectionState.Open);

        await conn1.CloseAsync();
        await conn2.CloseAsync();
    }
}
