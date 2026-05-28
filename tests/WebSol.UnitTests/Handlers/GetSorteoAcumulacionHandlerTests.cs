using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetSorteoAcumulacion;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;

namespace WebSol.UnitTests.Handlers;

public class GetSorteoAcumulacionHandlerTests
{
    private static readonly SorteoAcumulacionQuery DefaultQuery = new(IdDetalle: 1150);

    private static Mock<SorteoAcumulacionRepository> BuildRepoMock(List<SorteoAcumulacionItem> data)
    {
        var mock = new Mock<SorteoAcumulacionRepository>(
            new Mock<IWebSolConnectionFactory>().Object,
            Options.Create(new SpSchemaOptions()));
        mock.Setup(r => r.GetSorteoAcumulacionAsync(It.IsAny<SorteoAcumulacionQuery>()))
            .ReturnsAsync(data);
        return mock;
    }

    [Fact]
    public async Task HandleAsync_ReturnsListFromRepository()
    {
        var data = new List<SorteoAcumulacionItem>
        {
            new(1, "80107942", "70374793", "alias", "NOMBRE", 16326, -6326, 0, DateTime.Now, 89719, 7779, "Juan Condori")
        };
        var handler = new GetSorteoAcumulacionHandler(BuildRepoMock(data).Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task HandleAsync_CallsRepository_Once()
    {
        var repoMock = BuildRepoMock([]);
        var handler = new GetSorteoAcumulacionHandler(repoMock.Object);

        await handler.HandleAsync(DefaultQuery);

        repoMock.Verify(r => r.GetSorteoAcumulacionAsync(It.IsAny<SorteoAcumulacionQuery>()), Times.Once);
    }
}
