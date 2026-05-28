using FluentAssertions;
using Moq;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using Shared.Providers.Firestore;

namespace Shared.UnitTests;

public class FirestoreDbFactoryTests : IDisposable
{
    private readonly Mock<ISecretsService> _secrets = new();
    private readonly List<string> _setEnvVars = new();

    private FirestoreDbFactory CreateSut() => new(_secrets.Object);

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
    public async Task CreateAsync_Throws_WhenFsSecretEnvVarNotSet()
    {
        SetEnv("FS_ETL_EXECUTIVE_SECRET_NAME", null);

        var sut = CreateSut();
        var act = () => sut.CreateAsync(DatabaseType.EtlExecutive);

        await act.Should().ThrowAsync<Exception>()
            .WithMessage($"*{DatabaseType.EtlExecutive}*");
    }

    [Fact]
    public async Task CreateAsync_Throws_WhenUnsupportedDbType()
    {
        var sut = CreateSut();
        var act = () => sut.CreateAsync(DatabaseType.PromotionDb);

        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task CreateAsync_CallsSecretsService_WithCorrectSecretName()
    {
        SetEnv("FS_ETL_EXECUTIVE_SECRET_NAME", "fs-secret");
        _secrets.Setup(s => s.GetSecretDatabaseAsync("fs-secret"))
            .ThrowsAsync(new InvalidOperationException("stop here"));

        var sut = CreateSut();
        var act = () => sut.CreateAsync(DatabaseType.EtlExecutive);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _secrets.Verify(s => s.GetSecretDatabaseAsync("fs-secret"), Times.Once);
    }
}
