namespace WebSol.Infrastructure.External.PuntosInvitado;

public sealed class PuntosInvitadoOptions
{
    public const string SectionName = "PuntosInvitado";
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 5;
}
