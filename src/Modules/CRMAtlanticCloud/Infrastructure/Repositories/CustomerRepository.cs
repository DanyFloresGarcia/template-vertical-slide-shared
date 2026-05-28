using CRMAtlanticCloud.Domain;

namespace CRMAtlanticCloud.Infrastructure.Repositories;

public class CustomerRepository
{
    public Task<Customer?> GetByIdAsync(Guid id)
    {
        return Task.FromResult<Customer?>(new Customer { Id = id, Name = "Sample" });
    }
}