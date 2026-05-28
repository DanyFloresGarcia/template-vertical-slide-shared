using Shared.Abstractions.Models;
using WebSol.Infrastructure.Repositories;

namespace WebSol.Features.GetPromocionResultado;

public class GetPromocionResultadoHandler
{
    private readonly PromocionResultadoRepository _repository;

    public GetPromocionResultadoHandler(PromocionResultadoRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<List<PromocionResultadoItem>>> HandleAsync(PromocionResultadoQuery request, CancellationToken cancellationToken = default)
    {
        var items = await _repository.GetPromocionResultadoAsync(request);
        return Result<List<PromocionResultadoItem>>.Success(items);
    }
}
