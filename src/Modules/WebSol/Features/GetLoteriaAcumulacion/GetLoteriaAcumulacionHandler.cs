using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using WebSol.Infrastructure.Repositories;

namespace WebSol.Features.GetLoteriaAcumulacion;

public class GetLoteriaAcumulacionHandler : IHandler<LoteriaAcumulacionQuery, Result<List<LoteriaAcumulacionItem>>>
{
    private readonly LoteriaAcumulacionRepository _repository;

    public GetLoteriaAcumulacionHandler(LoteriaAcumulacionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<List<LoteriaAcumulacionItem>>> HandleAsync(LoteriaAcumulacionQuery request, CancellationToken cancellationToken = default)
    {
        var items = await _repository.GetLoteriaAcumulacionAsync(request);
        return Result<List<LoteriaAcumulacionItem>>.Success(items);
    }
}
