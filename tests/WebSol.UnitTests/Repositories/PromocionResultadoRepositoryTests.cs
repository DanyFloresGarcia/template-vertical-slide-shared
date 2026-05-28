using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Abstractions.Models;
using WebSol.Features.GetPromocionResultado;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.Repositories;
using WebSol.UnitTests.Helpers;

namespace WebSol.UnitTests.Repositories;

public class PromocionResultadoRepositoryTests
{
    [Theory]
    [InlineData("sch_ganadores", "sch_ganadores.usp_reporte_promociones_mixtas_resultado")]
    [InlineData("sch_colsat", "sch_colsat.usp_reporte_promociones_mixtas_resultado")]
    public async Task GetPromocionResultado_UsesConfiguredSchema(string schema, string expectedSp)
    {
        // Arrange
        var fakeConn = new FakeDbConnection();
        var factory = new Mock<IWebSolConnectionFactory>();
        factory.Setup(f => f.CreatePromotionResultadoAsync(default))
               .ReturnsAsync(fakeConn);

        var opts = Options.Create(new SpSchemaOptions { Ganadores = schema });
        var sut = new PromocionResultadoRepository(factory.Object, opts);
        var query = new PromocionResultadoQuery("41", "40");

        // Act
        var result = await sut.GetPromocionResultadoAsync(query);

        // Assert
        fakeConn.LastCommandText.Should().Be(expectedSp);
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPromocionResultado_DeduplicatesByIdJugadorOrigen()
    {
        // Arrange — simulate SP fan-out: same player appears twice with different ejecutivo
        var columns = new[]
        {
            "Posicion", "Bloque", "Puesto", "Cuenta", "IdJugadorOrigen",
            "Alias", "Nombres", "Premio", "MonedaPremio", "FechaSorteo", "NombreEjecutivo"
        };
        var rows = new List<object?[]>
        {
            new object?[] { 1L, "RANKING DIAMANTE", "1", "T001", 10917, "JD", "Juan Doe", 500m, "USD", "28-04-2026", "Ejecutivo A" },
            new object?[] { 2L, "RANKING DIAMANTE", "1", "T001", 10917, "JD", "Juan Doe", 500m, "USD", "28-04-2026", "Ejecutivo B" },
            new object?[] { 3L, "SORTEO", "", "T002", 20001, "JS", "Jane Smith", 300m, "USD", "28-04-2026", "Ejecutivo A" },
        };

        var fakeConn = new FakeDbConnection { ResultColumns = columns, ResultRows = rows };
        var factory = new Mock<IWebSolConnectionFactory>();
        factory.Setup(f => f.CreatePromotionResultadoAsync(default))
               .ReturnsAsync(fakeConn);

        var opts = Options.Create(new SpSchemaOptions { Ganadores = "sch_colsat" });
        var sut = new PromocionResultadoRepository(factory.Object, opts);
        var query = new PromocionResultadoQuery("42,43", "41,42");

        // Act
        var result = await sut.GetPromocionResultadoAsync(query);

        // Assert — 3 rows in, 2 out (player 10917 deduplicated, keeps first occurrence)
        result.Should().HaveCount(2);
        result.Select(r => r.IdJugadorOrigen).Should().OnlyHaveUniqueItems();
        result[0].IdJugadorOrigen.Should().Be(10917);
        result[0].NombreEjecutivo.Should().Be("Ejecutivo A");
        result[1].IdJugadorOrigen.Should().Be(20001);
    }
}
