using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.ListarEjecutivosCartera;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;


using WebSol.UnitTests.Helpers;

namespace WebSol.UnitTests.Handlers;

public class ListarEjecutivosCarteraHandlerTests
{
    private static Mock<EjecutivoCarteraRepository> BuildRepoMock(List<EjecutivoDto> data)
    {
        var mock = new Mock<EjecutivoCarteraRepository>(
            new Mock<IWebSolConnectionFactory>().Object,
            Options.Create(new SpSchemaOptions()));
        mock.Setup(r => r.ListarEjecutivosAsync()).ReturnsAsync(data);
        return mock;
    }

    [Fact]
    public async Task HandleAsync_ReturnsListFromRepository()
    {
        var data = new List<EjecutivoDto>
        {
            new() { CodigoEjecutivo = 9535, NombreEjecutivo = "JUAN PEREZ" },
            new() { CodigoEjecutivo = 7752, NombreEjecutivo = "MARIA GARCIA" }
        };
        var handler = new ListarEjecutivosCarteraHandler(BuildRepoMock(data).Object);

        var result = await handler.HandleAsync(new ListarEjecutivosCarteraQuery());

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().HaveCount(2);
    }

    [Fact]
    public async Task HandleAsync_ReturnsEmptyList_WhenNoData()
    {
        var handler = new ListarEjecutivosCarteraHandler(BuildRepoMock([]).Object);

        var result = await handler.HandleAsync(new ListarEjecutivosCarteraQuery());

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task HandleAsync_WrapsInSuccessResult()
    {
        var data = new List<EjecutivoDto> { new() { CodigoEjecutivo = 9535, NombreEjecutivo = "JUAN PEREZ" } };
        var handler = new ListarEjecutivosCarteraHandler(BuildRepoMock(data).Object);

        var result = await handler.HandleAsync(new ListarEjecutivosCarteraQuery());

        result.IsSuccess.Should().BeTrue();
        result.Data![0].CodigoEjecutivo.Should().Be(9535);
    }

    [Fact]
    public async Task HandleAsync_CallsRepository_Once()
    {
        var repoMock = BuildRepoMock([]);
        var handler = new ListarEjecutivosCarteraHandler(repoMock.Object);

        await handler.HandleAsync(new ListarEjecutivosCarteraQuery());

        repoMock.Verify(r => r.ListarEjecutivosAsync(), Times.Once);
    }
}
