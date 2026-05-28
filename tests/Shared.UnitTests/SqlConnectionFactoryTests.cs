using FluentAssertions;
using Moq;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using Shared.Providers.Sql;

namespace Shared.UnitTests;

public class SqlConnectionFactoryTests : IDisposable
{
    private readonly Mock<ISecretsService> _secrets = new();
    private readonly List<string> _setEnvVars = new();

    private SqlConnectionFactory CreateSut() => new(_secrets.Object);

    private void SetEnv(string key, string? value)
    {
        Environment.SetEnvironmentVariable(key, value);
        _setEnvVars.Add(key);
    }

    public void Dispose()
    {
        foreach (var key in _setEnvVars)
            Environment.SetEnvironmentVariable(key, null);
    }

    [Fact]
    public async Task CreateConnectionAsync_UsesEtlExecutiveSecret_WhenEnvVarSet()
    {
        const string connStr = "Server=etl-db;Database=EtlDb;TrustServerCertificate=True;";
        SetEnv("DB_ETL_EXECUTIVE_SECRET_NAME", "etl-secret");
        _secrets.Setup(s => s.GetSecretDatabaseAsync("etl-secret")).ReturnsAsync(connStr);

        var sut = CreateSut();
        var conn = await sut.CreateConnectionAsync(DatabaseType.EtlExecutive);

        conn.Should().NotBeNull();
        conn.ConnectionString.Should().Be(connStr);
    }

    [Fact]
    public async Task CreateConnectionAsync_UsesReportingSecret_WhenEnvVarSet()
    {
        const string connStr = "Server=rep-db;Database=ReportingDb;TrustServerCertificate=True;";
        SetEnv("DB_REPORTING_SECRET_NAME", "reporting-secret");
        _secrets.Setup(s => s.GetSecretDatabaseAsync("reporting-secret")).ReturnsAsync(connStr);

        var sut = CreateSut();
        var conn = await sut.CreateConnectionAsync(DatabaseType.Reporting);

        conn.Should().NotBeNull();
        conn.ConnectionString.Should().Be(connStr);
    }

    [Theory]
    [InlineData(DatabaseType.EtlExecutive, "DB_ETL_EXECUTIVE_SECRET_NAME")]
    [InlineData(DatabaseType.Reporting, "DB_REPORTING_SECRET_NAME")]
    public async Task CreateConnectionAsync_Throws_WhenEnvVarMissing(DatabaseType dbType, string envKey)
    {
        SetEnv(envKey, null);

        var sut = CreateSut();
        var act = () => sut.CreateConnectionAsync(dbType);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{dbType}*");
    }

    [Theory]
    [InlineData(DatabaseType.PromotionDb)]
    [InlineData(DatabaseType.PromotionResultadoDb)]
    public async Task CreateConnectionAsync_Throws_WhenPromotionTypesUsed(DatabaseType dbType)
    {
        var sut = CreateSut();
        var act = () => sut.CreateConnectionAsync(dbType);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*no soportado*");
    }
}
