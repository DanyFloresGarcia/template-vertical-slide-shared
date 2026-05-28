using FluentAssertions;
using Shared.Abstractions.Models;

namespace Shared.UnitTests;

public class SpSchemaOptionsTests
{
    [Fact]
    public void Defaults_UseOriginalSchemas()
    {
        var opts = new SpSchemaOptions();
        opts.Proyeccion.Should().Be("sch_proyeccion");
        opts.Ganadores.Should().Be("sch_ganadores");
        opts.Audiencia.Should().Be("sch_audiencia");
        opts.Participacion.Should().Be("sch_participacion");
    }

    [Fact]
    public void GcpOverride_AllPointToSchColsat()
    {
        var opts = new SpSchemaOptions
        {
            Proyeccion = "sch_colsat",
            Ganadores = "sch_colsat",
            Audiencia = "sch_colsat",
            Participacion = "sch_colsat"
        };
        opts.Proyeccion.Should().Be("sch_colsat");
        opts.Ganadores.Should().Be("sch_colsat");
        opts.Audiencia.Should().Be("sch_colsat");
        opts.Participacion.Should().Be("sch_colsat");
    }
}
