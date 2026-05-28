namespace WebSol.Infrastructure.Database;

public sealed class WebSolDatabaseOptions
{
    public const string SectionName = "WebSol:Database";
    public string? PromotionSecretName { get; init; }
    public string? PromotionResultadoSecretName { get; init; }
    public string? PromotionLocalConnection { get; init; }
    public string? PromotionResultadoLocalConnection { get; init; }
}
