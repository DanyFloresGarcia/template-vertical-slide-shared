using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetPromocionResultado;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;

namespace WebSol.UnitTests.Handlers;

public class GetPromocionResultadoHandlerTests
{
    private static readonly PromocionResultadoQuery DefaultQuery = new("41", "40");

    private static Mock<PromocionResultadoRepository> BuildRepoMock(List<PromocionResultadoItem> data)
    {
        var mock = new Mock<PromocionResultadoRepository>(
            new Mock<IWebSolConnectionFactory>().Object,
            Options.Create(new SpSchemaOptions()));
        mock.Setup(r => r.GetPromocionResultadoAsync(It.IsAny<PromocionResultadoQuery>()))
            .ReturnsAsync(data);
        return mock;
    }

    [Fact]
    public async Task HandleAsync_ReturnsListFromRepository()
    {
        var data = new List<PromocionResultadoItem>
        {
            new(1, "RANKING", "1", "80065346", 1945, "HAIDETL07", "HAIDE TORPOCO", 500m, "PEN", "06-02-2026", "Isabel Espinoza")
        };
        var handler = new GetPromocionResultadoHandler(BuildRepoMock(data).Object);

        var result = await handler.HandleAsync(DefaultQuery);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task HandleAsync_CallsRepository_Once()
    {
        var repoMock = BuildRepoMock([]);
        var handler = new GetPromocionResultadoHandler(repoMock.Object);

        await handler.HandleAsync(DefaultQuery);

        repoMock.Verify(r => r.GetPromocionResultadoAsync(It.IsAny<PromocionResultadoQuery>()), Times.Once);
    }
}
