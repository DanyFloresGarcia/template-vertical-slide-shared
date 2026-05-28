namespace WebSol.Features.GetLoteriaAcumulacion;

public record LoteriaAcumulacionQuery(
    int IdDetalle,
    string? Tarjeta = null,
    string? Documento = null,
    string? Nombres = null,
    int? Ejecutivo = null);
