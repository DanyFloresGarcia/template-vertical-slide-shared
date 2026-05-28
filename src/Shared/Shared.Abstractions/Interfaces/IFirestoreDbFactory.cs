
using Google.Cloud.Firestore;
using Shared.Abstractions.Models;

namespace Shared.Abstractions.Interfaces;

public interface IFirestoreDbFactory
{
    Task<FirestoreDb> CreateAsync(DatabaseType dbType);
}