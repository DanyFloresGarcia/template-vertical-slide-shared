using System.Data.Common;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Interfaces;
using WebSol.Infrastructure.Database;

namespace WebSol.UnitTests.Infrastructure;

public sealed class WebSolConnectionFactoryTests
{
    private static IWebSolConnectionFactory Build(
        WebSolDatabaseOptions options,
        ISecretsService? secrets = null)
    {
        var mock = secrets ?? Mock.Of<ISecretsService>();
        return new WebSolConnectionFactory(mock, Options.Create(options));
    }

    [Fact]
    public async Task CreatePromotionAsync_UsesAwsSecret_WhenSecretNameSet()
    {
        const string arn = "arn:aws:secretsmanager:us-west-2:123:secret:test";
        const string connStr = "Server=sql;Database=prom;TrustServerCertificate=true;";
        var secretsMock = new Mock<ISecretsService>();
        secretsMock
            .Setup(s => s.GetConnectionStringAsync(arn, "CONNECTION_PROMOTION_DB"))
            .ReturnsAsync(connStr);

        var sut = Build(new WebSolDatabaseOptions { PromotionSecretName = arn }, secretsMock.Object);
        var conn = await sut.CreatePromotionAsync();

        conn.ConnectionString.Should().Contain("Server=sql");
        secretsMock.Verify(s => s.GetConnectionStringAsync(arn, "CONNECTION_PROMOTION_DB"), Times.Once);
    }

    [Fact]
    public async Task CreatePromotionAsync_UsesLocalConnection_WhenSecretNameNull()
    {
        const string local = "Server=localhost;Database=prom;TrustServerCertificate=true;";
        var sut = Build(new WebSolDatabaseOptions { PromotionLocalConnection = local });

        var conn = await sut.CreatePromotionAsync();

        conn.ConnectionString.Should().Contain("Server=localhost");
    }

    [Fact]
    public async Task CreatePromotionAsync_Throws_WhenNeitherConfigured()
    {
        var sut = Build(new WebSolDatabaseOptions());

        var act = async () => await sut.CreatePromotionAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*WebSol:Promotion*");
    }

    [Fact]
    public async Task CreatePromotionResultadoAsync_UsesCorrectSecretKey()
    {
        const string arn = "arn:aws:secretsmanager:us-west-2:123:secret:test";
        const string connStr = "Server=sql;Database=resultado;TrustServerCertificate=true;";
        var secretsMock = new Mock<ISecretsService>();
        secretsMock
            .Setup(s => s.GetConnectionStringAsync(arn, "CONNECTION_PROMOTION_RESULTADO_DB"))
            .ReturnsAsync(connStr);

        var sut = Build(new WebSolDatabaseOptions { PromotionResultadoSecretName = arn }, secretsMock.Object);
        var conn = await sut.CreatePromotionResultadoAsync();

        conn.ConnectionString.Should().Contain("Server=sql");
        secretsMock.Verify(s => s.GetConnectionStringAsync(arn, "CONNECTION_PROMOTION_RESULTADO_DB"), Times.Once);
    }

    [Fact]
    public async Task CreatePromotionResultadoAsync_UsesLocalConnection_WhenSecretNameNull()
    {
        const string local = "Server=localhost;Database=resultado;TrustServerCertificate=true;";
        var sut = Build(new WebSolDatabaseOptions { PromotionResultadoLocalConnection = local });

        var conn = await sut.CreatePromotionResultadoAsync();

        conn.ConnectionString.Should().Contain("Server=localhost");
    }
}
