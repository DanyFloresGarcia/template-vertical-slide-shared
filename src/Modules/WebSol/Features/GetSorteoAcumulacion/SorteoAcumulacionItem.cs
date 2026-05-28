namespace WebSol.Features.GetSorteoAcumulacion;

public record SorteoAcumulacionItem(
    int Posicion,
    string Tarjeta,
    string Documento,
    string Alias,
    string Nombres,
    int Puntos,
    int FaltanPuntos,
    int Premio,
    DateTime FechaInicio,
    int IdJugadorOrigen,
    int IdEjecutivo,
    string NombreEjecutivo);
