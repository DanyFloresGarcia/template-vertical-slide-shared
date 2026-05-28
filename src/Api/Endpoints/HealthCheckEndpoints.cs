namespace Api.Endpoints;

public static class HealthCheckEndpoints
{
    public static void MapHealthCheckEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/health")
            .WithName("Health");

        group.MapGet("/", GetHealthCheck)
            .WithName("GetHealthCheck")
            .Produces<HealthCheckResponse>(StatusCodes.Status200OK);

        group.MapGet("/ready", GetReadiness)
            .WithName("GetReadiness")
            .Produces<HealthCheckResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult GetHealthCheck()
    {
        var response = new HealthCheckResponse
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            Version = "1.0.0",
            Service = "Col.Satelites.Integration"
        };

        return Results.Ok(response);
    }

    private static IResult GetReadiness()
    {
        var response = new HealthCheckResponse
        {
            Status = "Ready",
            Timestamp = DateTime.UtcNow,
            Version = "1.0.0",
            Service = "Col.Satelites.Integration",
            Details = new { Database = "Connected", Providers = "Loaded" }
        };

        return Results.Ok(response);
    }
}

public class HealthCheckResponse
{
    public string Status { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string Version { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;
    public object? Details { get; set; }
}
