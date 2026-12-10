using System.Net;
using System.Security.Cryptography;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace InterviewCoach.Api.Spike;

// Temporary R2 spike harness, deleted once R6 passes (Task 7).
public static class SpikeEndpoints
{
    private static readonly TimeSpan UploadUrlLifetime = TimeSpan.FromMinutes(10);

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/_spike").RequireAuthorization();

        group.MapPost("/upload-intent", (
            UploadIntentRequest request,
            IConfiguration configuration) =>
        {
            var (s3, bucket) = CreateClient(configuration);
            if (s3 is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "R2 is not configured");
            }

            using var client = s3;
            var objectKey = $"spike/{Guid.NewGuid():N}/{Path.GetFileName(request.FileName)}";
            var uploadUrl = client.GetPreSignedURL(new GetPreSignedUrlRequest
            {
                BucketName = bucket,
                Key = objectKey,
                Verb = HttpVerb.PUT,
                Expires = DateTime.UtcNow.Add(UploadUrlLifetime),
            });

            return Results.Ok(new { objectKey, uploadUrl });
        });

        group.MapPost("/upload-confirm", async (
            UploadConfirmRequest request,
            IConfiguration configuration,
            CancellationToken cancellationToken) =>
        {
            var (s3, bucket) = CreateClient(configuration);
            if (s3 is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "R2 is not configured");
            }

            using var client = s3;
            try
            {
                var metadata = await client.GetObjectMetadataAsync(bucket, request.ObjectKey, cancellationToken);
                var sizeMatches = metadata.ContentLength == request.SizeBytes;

                using var response = await client.GetObjectAsync(bucket, request.ObjectKey, cancellationToken);
                var hash = await SHA256.HashDataAsync(response.ResponseStream, cancellationToken);
                var hashMatches = string.Equals(
                    Convert.ToHexStringLower(hash),
                    request.Sha256.Trim(),
                    StringComparison.OrdinalIgnoreCase);

                return Results.Ok(new { exists = true, sizeMatches, hashMatches });
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
            {
                return Results.Ok(new { exists = false, sizeMatches = false, hashMatches = false });
            }
        });
    }

    private static (AmazonS3Client? Client, string Bucket) CreateClient(IConfiguration configuration)
    {
        var accountId = configuration["R2:AccountId"];
        var accessKeyId = configuration["R2:AccessKeyId"];
        var secretAccessKey = configuration["R2:SecretAccessKey"];
        var bucket = configuration["R2:Bucket"] ?? string.Empty;

        if (string.IsNullOrWhiteSpace(accountId)
            || string.IsNullOrWhiteSpace(accessKeyId)
            || string.IsNullOrWhiteSpace(secretAccessKey)
            || string.IsNullOrWhiteSpace(bucket))
        {
            return (null, bucket);
        }

        var client = new AmazonS3Client(
            new BasicAWSCredentials(accessKeyId, secretAccessKey),
            new AmazonS3Config
            {
                ServiceURL = $"https://{accountId}.r2.cloudflarestorage.com",
                ForcePathStyle = true,
                AuthenticationRegion = "auto",
            });

        return (client, bucket);
    }

    private sealed record UploadIntentRequest(string FileName, long SizeBytes, string Sha256);

    private sealed record UploadConfirmRequest(string ObjectKey, long SizeBytes, string Sha256);
}
