using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using WebSol.Pipelines;

namespace WebSol.UnitTests.Pipelines;

public record FakeRequest(string Value);

public class LoggingPipelineDecoratorTests
{
    private static readonly ILogger<LoggingPipelineDecorator<FakeRequest, Result<int>>> NullLogger =
        new Mock<ILogger<LoggingPipelineDecorator<FakeRequest, Result<int>>>>().Object;


    // CT-RR-H01: Handler implementación recibe CT
    [Fact]
    public async Task CT_RR_H01_Handler_ReceivesSameCancellationToken()
    {
        var cts = new CancellationTokenSource();
        CancellationToken captured = CancellationToken.None;

        var innerMock = new Mock<IHandler<FakeRequest, Result<int>>>();
        innerMock
            .Setup(h => h.HandleAsync(It.IsAny<FakeRequest>(), It.IsAny<CancellationToken>()))
            .Callback<FakeRequest, CancellationToken>((_, ct) => captured = ct)
            .ReturnsAsync(Result<int>.Success(1));

        await innerMock.Object.HandleAsync(new FakeRequest("x"), cts.Token);

        captured.Should().Be(cts.Token);
    }

    // CT-RR-H02: LoggingPipelineDecorator propaga CT al inner handler
    [Fact]
    public async Task CT_RR_H02_Decorator_PropagatesCancellationToken_ToInnerHandler()
    {
        var cts = new CancellationTokenSource();
        CancellationToken captured = CancellationToken.None;

        var innerMock = new Mock<IHandler<FakeRequest, Result<int>>>();
        innerMock
            .Setup(h => h.HandleAsync(It.IsAny<FakeRequest>(), It.IsAny<CancellationToken>()))
            .Callback<FakeRequest, CancellationToken>((_, ct) => captured = ct)
            .ReturnsAsync(Result<int>.Success(42));

        var decorator = new LoggingPipelineDecorator<FakeRequest, Result<int>>(innerMock.Object, NullLogger);

        await decorator.HandleAsync(new FakeRequest("test"), cts.Token);

        captured.Should().Be(cts.Token);
        innerMock.Verify(h => h.HandleAsync(It.IsAny<FakeRequest>(), cts.Token), Times.Once);
    }

    // CT-RR-H03: Backwards compat — call sin CT funciona (CancellationToken.None)
    [Fact]
    public async Task CT_RR_H03_Decorator_WorksWithoutExplicitCT_BackwardsCompat()
    {
        CancellationToken captured = new CancellationToken(true); // start cancelled to detect override

        var innerMock = new Mock<IHandler<FakeRequest, Result<int>>>();
        innerMock
            .Setup(h => h.HandleAsync(It.IsAny<FakeRequest>(), It.IsAny<CancellationToken>()))
            .Callback<FakeRequest, CancellationToken>((_, ct) => captured = ct)
            .ReturnsAsync(Result<int>.Success(99));

        var decorator = new LoggingPipelineDecorator<FakeRequest, Result<int>>(innerMock.Object, NullLogger);

        // Call without CT — uses default
        var result = await decorator.HandleAsync(new FakeRequest("compat"));

        result.IsSuccess.Should().BeTrue();
        captured.Should().Be(CancellationToken.None);
    }

    [Fact]
    public async Task Decorator_ReturnsInnerHandlerResult_Unchanged()
    {
        var expected = Result<int>.Success(77);
        var innerMock = new Mock<IHandler<FakeRequest, Result<int>>>();
        innerMock
            .Setup(h => h.HandleAsync(It.IsAny<FakeRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var decorator = new LoggingPipelineDecorator<FakeRequest, Result<int>>(innerMock.Object, NullLogger);

        var actual = await decorator.HandleAsync(new FakeRequest("x"));

        actual.Should().Be(expected);
    }

    [Fact]
    public async Task Decorator_PropagatesCancelledToken_WhenTokenAlreadyCancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        CancellationToken captured = CancellationToken.None;
        var innerMock = new Mock<IHandler<FakeRequest, Result<int>>>();
        innerMock
            .Setup(h => h.HandleAsync(It.IsAny<FakeRequest>(), It.IsAny<CancellationToken>()))
            .Callback<FakeRequest, CancellationToken>((_, ct) => captured = ct)
            .ReturnsAsync(Result<int>.Failure("cancelled", ErrorKind.Cancelled));

        var decorator = new LoggingPipelineDecorator<FakeRequest, Result<int>>(innerMock.Object, NullLogger);

        await decorator.HandleAsync(new FakeRequest("x"), cts.Token);

        captured.IsCancellationRequested.Should().BeTrue();
    }
}
