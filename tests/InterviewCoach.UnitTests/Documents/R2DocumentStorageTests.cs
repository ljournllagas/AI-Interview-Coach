using System.Web;
using InterviewCoach.Infrastructure.Documents;

namespace InterviewCoach.UnitTests.Documents;

public sealed class R2DocumentStorageTests
{
    [Fact]
    public void Put_request_disables_chunked_encoding_for_r2()
    {
        var storage = new R2DocumentStorage(new R2Options
        {
            AccountId = "acct",
            AccessKeyId = "k",
            SecretAccessKey = "s",
            Bucket = "b",
        });
        using var stream = new MemoryStream([1, 2, 3]);

        var request = storage.CreatePutRequest("deletion-ledger/x.json", stream, "application/json");

        Assert.False(request.UseChunkEncoding);
        Assert.Equal("b", request.BucketName);
        Assert.Equal("deletion-ledger/x.json", request.Key);
        Assert.Same(stream, request.InputStream);
        Assert.Equal("application/json", request.ContentType);
    }

    [Fact]
    public void Upload_url_is_presigned_for_the_bucket_key_and_content_type()
    {
        var storage = new R2DocumentStorage(new R2Options
        {
            AccountId = "acct",
            AccessKeyId = "k",
            SecretAccessKey = "s",
            Bucket = "b",
        });

        var upload = storage.CreateUploadUrl("incoming/x", "application/pdf", TimeSpan.FromMinutes(10));

        var url = new Uri(upload.Url);
        Assert.Equal("acct.r2.cloudflarestorage.com", url.Host);
        Assert.Equal("/b/incoming/x", url.AbsolutePath);
        var query = HttpUtility.ParseQueryString(url.Query);
        // Truncation of elapsed milliseconds makes the signed lifetime 599 or 600.
        Assert.InRange(int.Parse(query["X-Amz-Expires"]!), 599, 600);
        Assert.Contains("content-type", query["X-Amz-SignedHeaders"]);
        Assert.InRange(
            upload.ExpiresAt,
            DateTimeOffset.UtcNow.AddMinutes(9),
            DateTimeOffset.UtcNow.AddMinutes(11));
    }
}
