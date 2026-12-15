using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using InterviewCoach.Application.Documents;

namespace InterviewCoach.Infrastructure.Documents;
public sealed class R2DocumentStorage : IDocumentStorage
{
    private readonly R2Options options;
    private readonly Lazy<AmazonS3Client> client;

    public R2DocumentStorage(R2Options options)
    {
        this.options = options;
        client = new Lazy<AmazonS3Client>(CreateClient);
    }

    public PresignedUpload CreateUploadUrl(string key, string contentType, TimeSpan lifetime)
    {
        var expiresAt = DateTimeOffset.UtcNow.Add(lifetime);

        var url = client.Value.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = options.Bucket,
            Key = key,
            Verb = HttpVerb.PUT,
            ContentType = contentType,
            Expires = expiresAt.UtcDateTime,
        });

        return new PresignedUpload(url, expiresAt);
    }

    public async Task<StoredObject?> ReadAsync(string key, long maxBytes, CancellationToken cancellationToken)
    {
        long size;
        try
        {
            var metadata = await client.Value.GetObjectMetadataAsync(options.Bucket, key, cancellationToken);
            size = metadata.ContentLength;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (size > maxBytes)
        {
            return new StoredObject(size, null);
        }

        using var response = await client.Value.GetObjectAsync(options.Bucket, key, cancellationToken);
        using var buffer = new MemoryStream();
        await response.ResponseStream.CopyToAsync(buffer, cancellationToken);

        return new StoredObject(size, buffer.ToArray());
    }

    public async Task WriteAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(content, writable: false);
        await client.Value.PutObjectAsync(CreatePutRequest(key, stream, contentType), cancellationToken);
    }

    internal PutObjectRequest CreatePutRequest(string key, Stream stream, string contentType) =>
        new()
        {
            BucketName = options.Bucket,
            Key = key,
            InputStream = stream,
            ContentType = contentType,
            // R2 rejects the SDK's default aws-chunked streaming signature.
            UseChunkEncoding = false,
        };

    public async Task CopyAsync(string sourceKey, string destinationKey, CancellationToken cancellationToken)
    {
        await client.Value.CopyObjectAsync(
            new CopyObjectRequest
            {
                SourceBucket = options.Bucket,
                SourceKey = sourceKey,
                DestinationBucket = options.Bucket,
                DestinationKey = destinationKey,
            },
            cancellationToken);
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        await client.Value.DeleteObjectAsync(options.Bucket, key, cancellationToken);
    }

    private AmazonS3Client CreateClient() => new(
        new BasicAWSCredentials(options.AccessKeyId, options.SecretAccessKey),
        new AmazonS3Config
        {
            ServiceURL = $"https://{options.AccountId}.r2.cloudflarestorage.com",
            ForcePathStyle = true,
            AuthenticationRegion = "auto",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });
}
