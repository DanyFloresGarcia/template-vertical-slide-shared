using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetLoteriaAcumulacion;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;
using WebSol.UnitTests.Helpers;

namespace WebSol.UnitTests.Repositories;

public class LoteriaAcumulacionRepositoryTests
{
    [Theory]
    [InlineData("sch_proyeccion", "sch_proyeccion.usp_reporte_loteria_acumulacion")]
    [InlineData("sch_colsat", "sch_colsat.usp_reporte_loteria_acumulacion")]
    public async Task GetLoteriaAcumulacion_UsesConfiguredSchema(string schema, string expectedSp)
    {
        // Arrange
        var fakeConn = new FakeDbConnection();
        var factory = new Mock<IWebSolConnectionFactory>();
        factory.Setup(f => f.CreatePromotionAsync(default))
               .ReturnsAsync(fakeConn);

        var opts = Options.Create(new SpSchemaOptions { Proyeccion = schema });
        var sut = new LoteriaAcumulacionRepository(factory.Object, opts);
        var query = new LoteriaAcumulacionQuery(1, null, null, null, null);

        // Act
        var result = await sut.GetLoteriaAcumulacionAsync(query);

        // Assert
        fakeConn.LastCommandText.Should().Be(expectedSp);
        result.Should().BeEmpty();
    }
}
