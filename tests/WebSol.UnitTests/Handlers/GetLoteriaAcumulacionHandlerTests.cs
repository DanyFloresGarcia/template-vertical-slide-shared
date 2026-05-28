using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetLoteriaAcumulacion;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;

namespace WebSol.UnitTests.Handlers;

public class GetLoteriaAcumulacionHandlerTests
{
    private static readonly LoteriaAcumulacionQuery DefaultQuery = new(IdDetalle: 1153);

    private static Mock<LoteriaAcumulacionRepository> BuildRepoMock(List<LoteriaAcumulacionItem> data)
    {
        var mock = new Mock<LoteriaAcumulacionRepository>(
            new Mock<IWebSolConnectionFactory>().Object,
            Options.Create(new SpSchemaOptions()));
        mock.Setup(r => r.GetLoteriaAcumulacionAsync(It.IsAny<LoteriaAcumulacionQuery>()))
            .ReturnsAsync(data);
        return mock;
    }

    [Fact]
    public async Task HandleAsync_ReturnsListFromRepository()
    {
        var data = new List<LoteriaAcumulacionItem>
        {
            new(0, "80065346", "12345678", "alias", "NOMBRE", 5, 2, 0, DateTime.Now, 100, 7779, "Juan Condori")
        };
        var handler = new GetLoteriaAcumulacionHandler(BuildRepoMock(data).Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task HandleAsync_CallsRepository_Once()
    {
        var repoMock = BuildRepoMock([]);
        var handler = new GetLoteriaAcumulacionHandler(repoMock.Object);

        await handler.HandleAsync(DefaultQuery);

        repoMock.Verify(r => r.GetLoteriaAcumulacionAsync(It.IsAny<LoteriaAcumulacionQuery>()), Times.Once);
    }
}
