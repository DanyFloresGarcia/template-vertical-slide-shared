namespace WebSol.Features.GetPromocionResultado;

public record PromocionResultadoItem(
    long Posicion,
    string Bloque,
    string Puesto,
    string Cuenta,
    int IdJugadorOrigen,
    string Alias,
    string Nombres,
    decimal Premio,
    string MonedaPremio,
    string FechaSorteo,
    string NombreEjecutivo);
