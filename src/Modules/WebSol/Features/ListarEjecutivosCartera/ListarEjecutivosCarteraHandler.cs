using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using WebSol.Infrastructure.Repositories;

namespace WebSol.Features.ListarEjecutivosCartera;

public sealed record ListarEjecutivosCarteraQuery();

public class ListarEjecutivosCarteraHandler : IHandler<ListarEjecutivosCarteraQuery, Result<List<EjecutivoDto>>>
{
    private readonly EjecutivoCarteraRepository _repository;

    public ListarEjecutivosCarteraHandler(EjecutivoCarteraRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<List<EjecutivoDto>>> HandleAsync(ListarEjecutivosCarteraQuery request, CancellationToken cancellationToken = default)
    {
        var items = await _repository.ListarEjecutivosAsync();
        return Result<List<EjecutivoDto>>.Success(items);
    }
}
