namespace Shared.Abstractions.Models;

public sealed class SpSchemaOptions
{
    public const string SectionName = "SpSchema";

    public string Proyeccion { get; init; } = "sch_proyeccion";
    public string Ganadores { get; init; } = "sch_ganadores";
    public string Audiencia { get; init; } = "sch_audiencia";
    public string Participacion { get; init; } = "sch_participacion";
}
