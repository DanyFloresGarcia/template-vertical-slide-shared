using Google.Cloud.Firestore;
using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using Features.IngestData.Dtos;
using WebSol.Features.Abstractions;

namespace Infrastructure.Repositories;

public class GuestPortfolioFirestoreRepository : IGuestPortfolioExternal
{
    private readonly IFirestoreDbFactory _firestoreFactory;

    public GuestPortfolioFirestoreRepository(IFirestoreDbFactory firestoreFactory)
    {
        _firestoreFactory = firestoreFactory;
    }

    public async Task<List<GuestPortfolioDto>> GetDataAsync()
    {
        var firestore = await _firestoreFactory.CreateAsync(DatabaseType.EtlExecutive);

        var result = new List<GuestPortfolioDto>();

        int batchSize = 100;
        DocumentSnapshot? lastDoc = null;

        while (true)
        {
            Query query = firestore
                .Collection("dbanalitica_bd_bussines_inteligence_dataset_invitado_casino")
                .WhereNotEqualTo("id_tecnalis", 0)
                .OrderBy("id_tecnalis")
                .Limit(batchSize);

            if (lastDoc != null)
                query = query.StartAfter(lastDoc);

            var snapshot = await query.GetSnapshotAsync();

            if (snapshot.Documents.Count == 0)
                break;

            var batchData = snapshot.Documents
                .Select(doc => doc.ToDictionary())
                .Where(x =>
                    x.ContainsKey("cartera") &&
                    x["cartera"] != null &&
                    x["cartera"].ToString() != "")
                .Select(x => new GuestPortfolioDto
                {
                    Portfolio = x["cartera"]?.ToString()!,
                    IdPlayerOnline = Convert.ToInt32(x["id_tecnalis"]),
                    IdPlayerUnified = Convert.ToInt32(x["jugador_id"])
                })
                .ToList();

            result.AddRange(batchData);

            lastDoc = snapshot.Documents.Last();
        }

        return result;
    }
}