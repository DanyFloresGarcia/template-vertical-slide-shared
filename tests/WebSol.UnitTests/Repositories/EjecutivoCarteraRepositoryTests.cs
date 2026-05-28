using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;
using WebSol.UnitTests.Helpers;

namespace WebSol.UnitTests.Repositories;

public class EjecutivoCarteraRepositoryTests
{
    [Theory]
    [InlineData("sch_audiencia", "sch_audiencia.usp_listar_ejecutivos_cartera")]
    [InlineData("sch_colsat", "sch_colsat.usp_listar_ejecutivos_cartera")]
    public async Task ListarEjecutivos_UsesConfiguredSchema(string schema, string expectedSp)
    {
        // Arrange
        var fakeConn = new FakeDbConnection();
        var factory = new Mock<IWebSolConnectionFactory>();
        factory.Setup(f => f.CreatePromotionAsync(default))
               .ReturnsAsync(fakeConn);

        var opts = Options.Create(new SpSchemaOptions { Audiencia = schema });
        var sut = new EjecutivoCarteraRepository(factory.Object, opts);

        // Act
        var result = await sut.ListarEjecutivosAsync();

        // Assert
        fakeConn.LastCommandText.Should().Be(expectedSp);
        result.Should().BeEmpty();
    }
}
