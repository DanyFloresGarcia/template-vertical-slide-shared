using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using Domain.Entities.GuestPortfolio;
using WebSol.Features.Abstractions;

namespace WebSol.Features.IngestData;

public class IngestDataHandler : IHandler<IngestDataCommand, Result>
{
    private readonly IGuestPortfolioExternal _guestPortfolioExternal;
    private readonly IGuestPortfolioRepository _guestPortfolioRepository;

    public IngestDataHandler(
                             IGuestPortfolioExternal guestPortfolioExternal,
                             IGuestPortfolioRepository guestPortfolioRepository
                             )
    {
        _guestPortfolioExternal = guestPortfolioExternal;
        _guestPortfolioRepository = guestPortfolioRepository;
    }

    public async Task<Result> HandleAsync(IngestDataCommand request, CancellationToken cancellationToken = default)
    {
        try
        {
            // Obtencion de data de firestore GCP (Carteras)
            var data = await _guestPortfolioExternal.GetDataAsync();

            // 2. Distinct Firestore
            var carterasDistinct = data
                .Select(x => x.Portfolio)
                .Where(x => !string.IsNullOrEmpty(x))
                .Distinct()
                .ToList();

            // 3. SQL
            var carterasSql = await _guestPortfolioRepository.GetPortfolioAsync();

            // 4. Unión
            var todasLasCarteras = carterasDistinct
                .Union(carterasSql)
                .Where(x => !string.IsNullOrEmpty(x))
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            // 5. Asignar código
            var carterasConCodigo = todasLasCarteras
                .Select((cartera, index) => new
                {
                    Codigo = index + 1,
                    Cartera = cartera
                })
                .ToList();

            // 6. Diccionario
            var diccionario = carterasConCodigo
                .ToDictionary(x => x.Cartera, x => x.Codigo);

            // 7. Filtrar data
            var dataFiltrada = data
                .Where(x =>
                    !string.IsNullOrEmpty(x.Portfolio) &&
                    diccionario.ContainsKey(x.Portfolio) &&
                    x.IdPlayerOnline != 0)
                .ToList();

            Console.WriteLine($"Firestore: {data.Count}");
            Console.WriteLine($"Filtrados: {dataFiltrada.Count}");
            Console.WriteLine($"Carteras: {todasLasCarteras.Count}");

            // 8. UPSERT en SQL (aquí delegas)
            await _guestPortfolioRepository.UpsertGuestPortfoliosAsync(dataFiltrada, diccionario);

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(ex.Message);
        }
    }
}