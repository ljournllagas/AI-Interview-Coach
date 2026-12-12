using System.Globalization;
using System.Net;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Deletion;

[Collection("api")]
public sealed class RecentSignInTests(ApiFactory factory) : DeletionTestBase(factory)
{
    [Fact]
    public async Task Every_delete_route_rejects_an_old_sign_in()
    {
        Guid interviewId;
        Guid jobId;
        Guid resumeId;
        await using (var db = Factory.CreateDbContext())
        {
            interviewId = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
            jobId = await SeedJobDescriptionAsync(db, Hash('a'));
            resumeId = await SeedResumeAsync(db, Hash('b'));
        }

        using var host = Host();
        var issuedAt = DateTimeOffset.UtcNow.AddMinutes(-16).ToString("O", CultureInfo.InvariantCulture);
        var (client, token) = await ApiClient.SignedInAsync(host, issuedAt);

        var calls = new (string Path, object? Body)[]
        {
            ($"/api/v1/interviews/{interviewId}", null),
            ($"/api/v1/job-descriptions/{jobId}", null),
            ($"/api/v1/resumes/{resumeId}", null),
            ("/api/v1/data", new { confirm = "DELETE" }),
        };

        foreach (var (path, body) in calls)
        {
            var response = await ApiClient.SendAsync(client, HttpMethod.Delete, path, token, body);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var problem = await ApiClient.ReadJson(response);
            Assert.Equal("REAUTH_REQUIRED", problem.GetProperty("code").GetString());
            Assert.Equal("Sign in again to continue.", problem.GetProperty("detail").GetString());
        }

        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Interviews.AnyAsync(row => row.Id == interviewId, Ct));
        Assert.True(await check.JobDescriptions.AnyAsync(row => row.Id == jobId, Ct));
        Assert.True(await check.Resumes.AnyAsync(row => row.Id == resumeId, Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Single(Storage.Objects);
    }

    [Fact]
    public async Task Delete_succeeds_within_fifteen_minutes()
    {
        Guid interviewId;
        await using (var db = Factory.CreateDbContext())
        {
            interviewId = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
        }

        using var host = Host();
        var issuedAt = DateTimeOffset.UtcNow.AddMinutes(-10).ToString("O", CultureInfo.InvariantCulture);
        var (client, token) = await ApiClient.SignedInAsync(host, issuedAt);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/interviews/{interviewId}", token, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
