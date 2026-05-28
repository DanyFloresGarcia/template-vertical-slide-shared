namespace Api.Endpoints;

public static class CRMAtlanticCloudEndpoints
{
    public static void MapCRMAtlanticCloudEndpoints(this WebApplication app)
    {
        app.MapGet("/customers/{id}", async (Guid id, CRMAtlanticCloud.Infrastructure.Repositories.CustomerRepository repo) =>
        {
            var customer = await repo.GetByIdAsync(id);
            return customer is not null ? Results.Ok(customer) : Results.NotFound();
        });
    }
}