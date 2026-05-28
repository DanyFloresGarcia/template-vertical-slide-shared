using Amazon.S3;
using Amazon.S3.Model;
using Shared.Abstractions.Interfaces;

namespace Shared.Providers.S3;

public class S3Service : IS3Service
{
    private readonly IAmazonS3 _s3Client;

    public S3Service(IAmazonS3 s3Client)
    {
        _s3Client = s3Client ?? throw new ArgumentNullException(nameof(s3Client));
    }

    public async Task UploadAsync(string bucket, string key, Stream content)
    {
        if (string.IsNullOrWhiteSpace(bucket))
            throw new ArgumentException("Bucket name cannot be null or empty", nameof(bucket));

        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Key cannot be null or empty", nameof(key));

        if (content == null)
            throw new ArgumentNullException(nameof(content));

        try
        {
            var request = new PutObjectRequest
            {
                BucketName = bucket,
                Key = key,
                InputStream = content
            };

            await _s3Client.PutObjectAsync(request);
        }
        catch (AmazonS3Exception ex)
        {
            throw new InvalidOperationException($"Failed to upload object '{key}' to bucket '{bucket}'", ex);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Error uploading to S3: {ex.Message}", ex);
        }
    }

    public async Task<Stream> DownloadAsync(string bucket, string key)
    {
        if (string.IsNullOrWhiteSpace(bucket))
            throw new ArgumentException("Bucket name cannot be null or empty", nameof(bucket));

        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Key cannot be null or empty", nameof(key));

        try
        {
            var request = new GetObjectRequest
            {
                BucketName = bucket,
                Key = key
            };

            var response = await _s3Client.GetObjectAsync(request);
            var memoryStream = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memoryStream);
            memoryStream.Position = 0;

            return memoryStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException($"Object '{key}' not found in bucket '{bucket}'", ex);
        }
        catch (AmazonS3Exception ex)
        {
            throw new InvalidOperationException($"Failed to download object '{key}' from bucket '{bucket}'", ex);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Error downloading from S3: {ex.Message}", ex);
        }
    }
}