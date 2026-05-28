using Features.IngestData.Dtos;

namespace WebSol.Features.Abstractions;

public interface IGuestPortfolioExternal
{
    Task<List<GuestPortfolioDto>> GetDataAsync();
}