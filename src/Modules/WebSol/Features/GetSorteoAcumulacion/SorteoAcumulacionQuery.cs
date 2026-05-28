namespace WebSol.Features.GetSorteoAcumulacion;

public record SorteoAcumulacionQuery(
    int IdDetalle,
    string? Tarjeta = null,
    string? Documento = null,
    string? Nombres = null,
    int? TieneOpciones = null,
    int? Ejecutivo = null);
