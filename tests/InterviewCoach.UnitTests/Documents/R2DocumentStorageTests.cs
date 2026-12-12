using System.Web;
using InterviewCoach.Infrastructure.Documents;

namespace InterviewCoach.UnitTests.Documents;

public sealed class R2DocumentStorageTests
{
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
        Assert.Contains("X-Amz-Expires=600", url.Query);
        var query = HttpUtility.ParseQueryString(url.Query);
        Assert.Contains("content-type", query["X-Amz-SignedHeaders"]);
        Assert.InRange(
            upload.ExpiresAt,
            DateTimeOffset.UtcNow.AddMinutes(9),
            DateTimeOffset.UtcNow.AddMinutes(11));
    }
}
