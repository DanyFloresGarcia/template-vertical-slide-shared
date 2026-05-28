using Features.IngestData.Dtos;

namespace Domain.Entities.GuestPortfolio;

public interface IGuestPortfolioRepository
{
    Task<List<string>> GetPortfolioAsync();
    Task UpsertGuestPortfoliosAsync(List<GuestPortfolioDto> data, Dictionary<string, int> diccionarity);
} 