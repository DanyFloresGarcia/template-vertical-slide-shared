using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetEtiquetasInvitado;
using WebSol.Infrastructure.External;
using WebSol.Infrastructure.External.EtiquetasPromociones;

namespace WebSol.UnitTests.Handlers;

public class GetEtiquetasInvitadoHandlerTests
{
    private static readonly GetEtiquetasInvitadoQuery DefaultQuery = new(IdJugador: 88);
    private static readonly ILogger<GetEtiquetasInvitadoHandler> NullLogger =
        new Mock<ILogger<GetEtiquetasInvitadoHandler>>().Object;

    private static EtiquetasInvitadoResponse BuildValidResponse(int idJugador, int itemCount)
    {
        var items = Enumerable.Range(1, itemCount)
            .Select(i => new EtiquetaPromocionItem(
                IdPromocion: 10 + i,
                IdEjecucionSegmento: 1200 + i,
                IdParticipante: 228941094L + i,
                TipoEtiqueta: "Último Final",
                Etiqueta: $"etiqueta-{i}",
                EtiquetaHtml: $"<div>etiqueta-{i}</div>",
                NombrePromocion: null))
            .ToList();

        return new EtiquetasInvitadoResponse(idJugador, items);
    }

    // CT-EI-U01: Handler retorna OK con response upstream válido
    [Fact]
    public async Task HandleAsync_ReturnsSuccess_WhenClientReturnsValidResponse()
    {
        var upstream = BuildValidResponse(idJugador: 88, itemCount: 9);
        var clientMock = new Mock<IEtiquetasPromocionesClient>();
        clientMock
            .Setup(c => c.GetEtiquetasAsync(88, It.IsAny<CancellationToken>()))
            .ReturnsAsync(upstream);

        var handler = new GetEtiquetasInvitadoHandler(clientMock.Object, NullLogger);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.IdJugadorUnificado.Should().Be(88);
        result.Data.EtiquetasPromociones.Should().HaveCount(9);

        var firstItem = result.Data.EtiquetasPromociones[0];
        firstItem.IdPromocion.Should().Be(11);
        firstItem.IdEjecucionSegmento.Should().Be(1201);
        firstItem.IdParticipante.Should().Be(228941095L);
        firstItem.TipoEtiqueta.Should().Be("Último Final");
        firstItem.Etiqueta.Should().Be("etiqueta-1");
        firstItem.EtiquetaHtml.Should().Be("<div>etiqueta-1</div>");
        firstItem.NombrePromocion.Should().BeNull();
    }

    // CT-EI-U02: Handler retorna OK con array vacío
    [Fact]
    public async Task HandleAsync_ReturnsSuccess_WhenClientReturnsEmptyEtiquetas()
    {
        var upstream = new EtiquetasInvitadoResponse(88, []);
        var clientMock = new Mock<IEtiquetasPromocionesClient>();
        clientMock
            .Setup(c => c.GetEtiquetasAsync(88, It.IsAny<CancellationToken>()))
            .ReturnsAsync(upstream);

        var handler = new GetEtiquetasInvitadoHandler(clientMock.Object, NullLogger);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsSuccess.Should().BeTrue();
        result.Data!.EtiquetasPromociones.Should().BeEmpty();
    }

    // CT-EI-U03: Handler retorna Failure cuando cliente lanza HttpRequestException
    [Fact]
    public async Task HandleAsync_ReturnsFailure_WhenClientThrowsHttpRequestException()
    {
        var clientMock = new Mock<IEtiquetasPromocionesClient>();
        clientMock
            .Setup(c => c.GetEtiquetasAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("upstream error"));

        var handler = new GetEtiquetasInvitadoHandler(clientMock.Object, NullLogger);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Upstream);
        result.Error.Should().NotBeNullOrWhiteSpace();
    }

    // CT-EI-U04: Handler retorna Failure cuando upstream success=false
    [Fact]
    public async Task HandleAsync_ReturnsFailure_WhenClientIndicatesUpstreamSuccessFalse()
    {
        var clientMock = new Mock<IEtiquetasPromocionesClient>();
        clientMock
            .Setup(c => c.GetEtiquetasAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UpstreamResponseException("upstream success=false"));

        var handler = new GetEtiquetasInvitadoHandler(clientMock.Object, NullLogger);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Upstream);
    }

    // CT-EI-U05: TaskCanceledException sin token cancelado = HttpClient timeout → Upstream
    [Fact]
    public async Task HandleAsync_ReturnsFailureUpstream_WhenClientThrowsTaskCanceledExceptionWithoutTokenCancellation()
    {
        var clientMock = new Mock<IEtiquetasPromocionesClient>();
        clientMock
            .Setup(c => c.GetEtiquetasAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("HttpClient timeout"));

        var handler = new GetEtiquetasInvitadoHandler(clientMock.Object, NullLogger);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Upstream);
    }

    // CT-EI-U06: Handler propaga CancellationToken al cliente
    [Fact]
    public async Task HandleAsync_PropagatesCancellationToken_ToClient()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        CancellationToken capturedToken = default;
        var clientMock = new Mock<IEtiquetasPromocionesClient>();
        clientMock
            .Setup(c => c.GetEtiquetasAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<int, CancellationToken>((_, ct) => capturedToken = ct)
            .ThrowsAsync(new TaskCanceledException("cancelled by token"));

        var handler = new GetEtiquetasInvitadoHandler(clientMock.Object, NullLogger);

        var result = await handler.HandleAsync(DefaultQuery, cts.Token);

        capturedToken.IsCancellationRequested.Should().BeTrue();
        result.IsFailure.Should().BeTrue();
        result.ErrorKind.Should().Be(ErrorKind.Cancelled);
    }
}
