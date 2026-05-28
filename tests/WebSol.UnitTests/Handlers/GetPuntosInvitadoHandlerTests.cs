using FluentAssertions;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetPuntosInvitado;
using WebSol.Infrastructure.External;
using WebSol.Infrastructure.External.PuntosInvitado;

namespace WebSol.UnitTests.Handlers;

public class GetPuntosInvitadoHandlerTests
{
    private const int PlayerId = 518356;
    private static readonly GetPuntosInvitadoQuery DefaultQuery = new(PlayerId);

    private static PuntosInvitadoResponse BuildValidResponse(int idJugador, int itemCount, decimal totalPoints)
    {
        var items = Enumerable.Range(1, itemCount)
            .Select(i => new DetallePuntoItem(
                Fecha: $"2026-04-{i:D2}",
                TotalPuntos: 100m * i))
            .ToList();

        return new PuntosInvitadoResponse(idJugador, totalPoints, items);
    }

    // CT-PI-U01: Handler retorna OK con response upstream válido
    [Fact]
    public async Task HandleAsync_ReturnsSuccess_WhenClientReturnsValidResponse()
    {
        var upstream = BuildValidResponse(idJugador: PlayerId, itemCount: 3, totalPoints: 1298.43m);
        var clientMock = new Mock<IPuntosInvitadoClient>();
        clientMock
            .Setup(c => c.GetPuntosAsync(PlayerId, It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(upstream);

        var handler = new GetPuntosInvitadoHandler(clientMock.Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.IdJugador.Should().Be(PlayerId);
        result.Data.TotalPuntos.Should().Be(1298.43m);
        result.Data.DetallesPuntos.Should().HaveCount(3);

        var firstItem = result.Data.DetallesPuntos[0];
        firstItem.Fecha.Should().Be("2026-04-01");
        firstItem.TotalPuntos.Should().Be(100m);
    }

    // CT-PI-U02: Handler retorna OK con detallesPuntos vacíos
    [Fact]
    public async Task HandleAsync_ReturnsSuccess_WhenClientReturnsEmptyDetalles()
    {
        var upstream = new PuntosInvitadoResponse(PlayerId, 0m, []);
        var clientMock = new Mock<IPuntosInvitadoClient>();
        clientMock
            .Setup(c => c.GetPuntosAsync(PlayerId, It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(upstream);

        var handler = new GetPuntosInvitadoHandler(clientMock.Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsSuccess.Should().BeTrue();
        result.Data!.TotalPuntos.Should().Be(0m);
        result.Data.DetallesPuntos.Should().BeEmpty();
    }

    // CT-PI-U03: Handler retorna Failure cuando cliente lanza HttpRequestException
    [Fact]
    public async Task HandleAsync_ReturnsFailure_WhenClientThrowsHttpRequestException()
    {
        var clientMock = new Mock<IPuntosInvitadoClient>();
        clientMock
            .Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("upstream error"));

        var handler = new GetPuntosInvitadoHandler(clientMock.Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Upstream);
        result.Error.Should().NotBeNullOrWhiteSpace();
    }

    // CT-PI-U04: Handler retorna Failure cuando upstream success=false
    [Fact]
    public async Task HandleAsync_ReturnsFailure_WhenClientIndicatesUpstreamSuccessFalse()
    {
        var clientMock = new Mock<IPuntosInvitadoClient>();
        clientMock
            .Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UpstreamResponseException("upstream success=false"));

        var handler = new GetPuntosInvitadoHandler(clientMock.Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Upstream);
    }

    // CT-PI-U05: TaskCanceledException sin token cancelado = HttpClient timeout → Upstream
    [Fact]
    public async Task HandleAsync_ReturnsFailureUpstream_WhenClientThrowsTaskCanceledExceptionWithoutTokenCancellation()
    {
        var clientMock = new Mock<IPuntosInvitadoClient>();
        clientMock
            .Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("HttpClient timeout"));

        var handler = new GetPuntosInvitadoHandler(clientMock.Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Upstream);
    }

    // CT-PI-U06: Handler propaga CancellationToken al cliente
    [Fact]
    public async Task HandleAsync_PropagatesCancellationToken_ToClient()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        CancellationToken capturedToken = default;
        var clientMock = new Mock<IPuntosInvitadoClient>();
        clientMock
            .Setup(c => c.GetPuntosAsync(It.IsAny<int>(), It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>(), It.IsAny<CancellationToken>()))
            .Callback<int, DateOnly?, DateOnly?, CancellationToken>((_, _1, _2, ct) => capturedToken = ct)
            .ThrowsAsync(new TaskCanceledException("cancelled by token"));

        var handler = new GetPuntosInvitadoHandler(clientMock.Object);

        var result = await handler.HandleAsync(DefaultQuery, cts.Token);

        capturedToken.IsCancellationRequested.Should().BeTrue();
        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Cancelled);
    }
}
