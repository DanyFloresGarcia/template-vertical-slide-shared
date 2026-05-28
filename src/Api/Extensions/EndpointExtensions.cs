using Api.Endpoints;

namespace Api.Extensions;

public static class EndpointExtensions
{
    public static void MapApiEndpoints(this WebApplication app)
    {
        app.MapWebSolEndpoints();
        app.MapCRMAtlanticCloudEndpoints();
    }
}