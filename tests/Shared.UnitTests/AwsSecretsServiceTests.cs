using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using FluentAssertions;
using Moq;
using Shared.Providers.Secrets;

namespace Shared.UnitTests;

public class AwsSecretsServiceTests
{
    private readonly Mock<IAmazonSecretsManager> _client = new();

    private AwsSecretsService CreateSut() => new(_client.Object);

    private void SetupSecretString(string secretName, string secretValue)
    {
        _client.Setup(c => c.GetSecretValueAsync(
                It.Is<GetSecretValueRequest>(r => r.SecretId == secretName),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetSecretValueResponse { SecretString = secretValue });
    }

    // AwsSecretsService constructor
    [Fact]
    public void Constructor_ThrowsArgumentNull_WhenClientIsNull()
    {
        var act = () => new AwsSecretsService(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // GetSecretDatabaseAsync
    [Fact]
    public async Task GetSecretDatabaseAsync_ThrowsArgumentException_WhenSecretNameEmpty()
    {
        var sut = CreateSut();
        var act = () => sut.GetSecretDatabaseAsync(string.Empty);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Secret name*");
    }

    [Fact]
    public async Task GetSecretDatabaseAsync_ThrowsArgumentException_WhenSecretNameWhitespace()
    {
        var sut = CreateSut();
        var act = () => sut.GetSecretDatabaseAsync("   ");
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GetSecretDatabaseAsync_ReturnsConnectionString_WhenSecretValid()
    {
        var json = """{"Server":"db.example.com","Database":"MyDb","User":"admin","Password":"p@ssw0rd"}""";
        SetupSecretString("my-secret", json);

        var sut = CreateSut();
        var result = await sut.GetSecretDatabaseAsync("my-secret");

        result.Should().Contain("Server=db.example.com");
        result.Should().Contain("Database=MyDb");
        result.Should().Contain("User Id=admin");
        result.Should().Contain("Password=p@ssw0rd");
        result.Should().Contain("TrustServerCertificate=True");
    }

    [Fact]
    public async Task GetSecretDatabaseAsync_ThrowsInvalidOperation_WhenSecretNotFound()
    {
        _client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ResourceNotFoundException("not found"));

        var sut = CreateSut();
        var act = () => sut.GetSecretDatabaseAsync("missing-secret");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*missing-secret*not found*");
    }

    [Fact]
    public async Task GetSecretDatabaseAsync_ThrowsInvalidOperation_WhenAwsException()
    {
        _client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonSecretsManagerException("access denied"));

        var sut = CreateSut();
        var act = () => sut.GetSecretDatabaseAsync("my-secret");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*my-secret*access denied*");
    }

    // GetConnectionStringAsync
    [Fact]
    public async Task GetConnectionStringAsync_ThrowsArgumentException_WhenSecretNameEmpty()
    {
        var sut = CreateSut();
        var act = () => sut.GetConnectionStringAsync(string.Empty, "someKey");
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Secret name*");
    }

    [Fact]
    public async Task GetConnectionStringAsync_ThrowsArgumentException_WhenConnectionKeyEmpty()
    {
        var sut = CreateSut();
        var act = () => sut.GetConnectionStringAsync("my-secret", string.Empty);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Connection key*");
    }

    [Fact]
    public async Task GetConnectionStringAsync_ReturnsValue_WhenKeyExists()
    {
        var connStr = "Server=localhost;Database=Test;";
        var json = "{\"CONNECTION_PROMOTION_DB\": \"" + connStr + "\"}";
        SetupSecretString("my-secret", json);

        var sut = CreateSut();
        var result = await sut.GetConnectionStringAsync("my-secret", "CONNECTION_PROMOTION_DB");

        result.Should().Be(connStr);
    }

    [Fact]
    public async Task GetConnectionStringAsync_ThrowsInvalidOperation_WhenKeyNotFound()
    {
        var json = """{"OTHER_KEY": "some-value"}""";
        SetupSecretString("my-secret", json);

        var sut = CreateSut();
        var act = () => sut.GetConnectionStringAsync("my-secret", "MISSING_KEY");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*MISSING_KEY*my-secret*");
    }

    [Fact]
    public async Task GetConnectionStringAsync_ThrowsInvalidOperation_WhenSecretNotFound()
    {
        _client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ResourceNotFoundException("not found"));

        var sut = CreateSut();
        var act = () => sut.GetConnectionStringAsync("missing-secret", "ANY_KEY");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*missing-secret*");
    }

    // GetKeyValuePairsAsync — CT-SR-U01
    [Fact]
    public async Task GetKeyValuePairsAsync_ReturnsDict_WhenSecretIsValidJson()
    {
        var json = """{"PuntosInvitado__ApiKey":"test-key-xyz"}""";
        SetupSecretString("test-secret", json);

        var sut = CreateSut();
        var result = await sut.GetKeyValuePairsAsync("test-secret");

        result.Should().ContainKey("PuntosInvitado__ApiKey");
        result["PuntosInvitado__ApiKey"].Should().Be("test-key-xyz");
    }

    // CT-SR-U02
    [Fact]
    public async Task GetKeyValuePairsAsync_ReturnsMultipleKeys_WhenSecretHasMultipleEntries()
    {
        var json = """{"PuntosInvitado__ApiKey":"key-a","OtroServicio__ApiKey":"key-b"}""";
        SetupSecretString("test-secret", json);

        var sut = CreateSut();
        var result = await sut.GetKeyValuePairsAsync("test-secret");

        result.Should().HaveCount(2);
        result.Should().ContainKey("PuntosInvitado__ApiKey").WhoseValue.Should().Be("key-a");
        result.Should().ContainKey("OtroServicio__ApiKey").WhoseValue.Should().Be("key-b");
    }

    // CT-SR-U03
    [Fact]
    public async Task GetKeyValuePairsAsync_ThrowsInvalidOperation_WhenSecretIsNotValidJson()
    {
        SetupSecretString("bad-secret", "this is not json");

        var sut = CreateSut();
        var act = () => sut.GetKeyValuePairsAsync("bad-secret");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*bad-secret*");
    }

    // CT-SR-U04
    [Fact]
    public async Task GetKeyValuePairsAsync_ThrowsInvalidOperation_WhenSecretNotFound()
    {
        _client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ResourceNotFoundException("not found"));

        var sut = CreateSut();
        var act = () => sut.GetKeyValuePairsAsync("missing-secret");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*missing-secret*");
    }

    // CT-SR-U05
    [Fact]
    public async Task GetKeyValuePairsAsync_ThrowsInvalidOperation_WhenSecretsManagerFails()
    {
        _client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonSecretsManagerException("access denied"));

        var sut = CreateSut();
        var act = () => sut.GetKeyValuePairsAsync("test-secret");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*test-secret*");
    }
}
