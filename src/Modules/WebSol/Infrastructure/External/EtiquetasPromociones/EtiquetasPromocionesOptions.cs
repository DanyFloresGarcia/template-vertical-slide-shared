namespace WebSol.Infrastructure.External.EtiquetasPromociones;

public sealed class EtiquetasPromocionesOptions
{
    public const string SectionName = "EtiquetasPromociones";
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 5;
    public int RetryCount { get; set; } = 1;
}
