using Shared.Abstractions.Models;
using WebSol.Infrastructure.Repositories;

namespace WebSol.Features.GetSorteoAcumulacion;

public class GetSorteoAcumulacionHandler
{
    private readonly SorteoAcumulacionRepository _repository;

    public GetSorteoAcumulacionHandler(SorteoAcumulacionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<List<SorteoAcumulacionItem>>> HandleAsync(SorteoAcumulacionQuery request, CancellationToken cancellationToken = default)
    {
        var items = await _repository.GetSorteoAcumulacionAsync(request);
        return Result<List<SorteoAcumulacionItem>>.Success(items);
    }
}
