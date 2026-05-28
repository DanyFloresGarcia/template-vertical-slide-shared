using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetSorteoAcumulacion;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;
using WebSol.UnitTests.Helpers;

namespace WebSol.UnitTests.Repositories;

public class SorteoAcumulacionRepositoryTests
{
    [Theory]
    [InlineData("sch_proyeccion", "sch_proyeccion.usp_reporte_torneo_ranking")]
    [InlineData("sch_colsat", "sch_colsat.usp_reporte_torneo_ranking")]
    public async Task GetSorteoAcumulacion_UsesConfiguredSchema(string schema, string expectedSp)
    {
        // Arrange
        var fakeConn = new FakeDbConnection();
        var factory = new Mock<IWebSolConnectionFactory>();
        factory.Setup(f => f.CreatePromotionAsync(default))
               .ReturnsAsync(fakeConn);

        var opts = Options.Create(new SpSchemaOptions { Proyeccion = schema });
        var sut = new SorteoAcumulacionRepository(factory.Object, opts);
        var query = new SorteoAcumulacionQuery(1);

        // Act
        var result = await sut.GetSorteoAcumulacionAsync(query);

        // Assert
        fakeConn.LastCommandText.Should().Be(expectedSp);
        result.Should().BeEmpty();
    }
}
