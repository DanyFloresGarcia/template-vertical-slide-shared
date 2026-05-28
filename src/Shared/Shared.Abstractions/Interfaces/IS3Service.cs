namespace Shared.Abstractions.Interfaces;

public interface IS3Service
{
    Task UploadAsync(string bucket, string key, Stream content);
    Task<Stream> DownloadAsync(string bucket, string key);
}