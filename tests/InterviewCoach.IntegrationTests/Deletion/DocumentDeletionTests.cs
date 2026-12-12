using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Deletion;

[Collection("api")]
public sealed class DocumentDeletionTests(ApiFactory factory) : DeletionTestBase(factory)
{
    [Fact]
    public async Task Delete_resume_removes_objects_versions_and_matching_cache_rows()
    {
        Guid resumeId;
        List<string> objectKeys;
        await using (var db = Factory.CreateDbContext())
        {
            resumeId = await SeedResumeAsync(db, Hash('a'), Hash('b'));
            objectKeys = await db.ResumeVersions
                .Where(version => version.ResumeId == resumeId)
                .OrderBy(version => version.VersionNumber)
                .Select(version => version.R2ObjectKey)
                .ToListAsync(Ct);
            await SeedCacheAsync(db, "resume", Hash('a'));
            await SeedCacheAsync(db, "resume", Hash('b'));
            await SeedCacheAsync(db, "resume", Hash('c'));
            await SeedCacheAsync(db, "job_description", Hash('a'));
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/resumes/{resumeId}", token, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        foreach (var key in objectKeys)
        {
            Assert.False(Storage.Objects.ContainsKey(key));
        }

        await using var check = Factory.CreateDbContext();
        Assert.False(await check.Resumes.AnyAsync(row => row.Id == resumeId, Ct));
        Assert.False(await check.ResumeVersions.AnyAsync(version => version.ResumeId == resumeId, Ct));
        var cached = await check.DocumentAnalysisCache
            .Select(entry => entry.Kind + ":" + entry.TextHash)
            .ToListAsync(Ct);
        Assert.DoesNotContain($"resume:{Hash('a')}", cached);
        Assert.DoesNotContain($"resume:{Hash('b')}", cached);
        Assert.Contains($"resume:{Hash('c')}", cached);
        Assert.Contains($"job_description:{Hash('a')}", cached);
        var tombstone = await check.DeletionTombstones.SingleAsync(Ct);
        Assert.Equal("resume", tombstone.EntityType);
        Assert.Equal(resumeId.ToString(), tombstone.EntityId);
        Assert.StartsWith(
            $"deletion-ledger/{tombstone.DeletedAt:yyyy}/{tombstone.DeletedAt:MM}/resumes/", tombstone.R2LedgerKey);
        Assert.True(Storage.Objects.ContainsKey(tombstone.R2LedgerKey!));
        using var payload = JsonDocument.Parse(Storage.Objects[tombstone.R2LedgerKey!]);
        Assert.Equal("resume", payload.RootElement.GetProperty("entityType").GetString());
        Assert.True(await check.AuditEvents.AnyAsync(entry => entry.EventType == "document.deleted", Ct));
    }

    [Fact]
    public async Task Delete_job_description_removes_versions_and_matching_cache_rows()
    {
        Guid jobId;
        await using (var db = Factory.CreateDbContext())
        {
            jobId = await SeedJobDescriptionAsync(db, Hash('a'), Hash('b'));
            await SeedCacheAsync(db, "job_description", Hash('a'));
            await SeedCacheAsync(db, "job_description", Hash('b'));
            await SeedCacheAsync(db, "job_description", Hash('c'));
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/job-descriptions/{jobId}", token, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.JobDescriptions.AnyAsync(row => row.Id == jobId, Ct));
        Assert.False(await check.JobDescriptionVersions.AnyAsync(version => version.JobDescriptionId == jobId, Ct));
        var cached = await check.DocumentAnalysisCache.Select(entry => entry.TextHash).ToListAsync(Ct);
        Assert.DoesNotContain(Hash('a'), cached);
        Assert.DoesNotContain(Hash('b'), cached);
        Assert.Contains(Hash('c'), cached);
        var tombstone = await check.DeletionTombstones.SingleAsync(Ct);
        Assert.Equal("job_description", tombstone.EntityType);
        Assert.StartsWith(
            $"deletion-ledger/{tombstone.DeletedAt:yyyy}/{tombstone.DeletedAt:MM}/job-descriptions/",
            tombstone.R2LedgerKey);
        // The JD has no R2 object, so only its tombstone is stored.
        Assert.Equal(tombstone.R2LedgerKey, Assert.Single(Storage.Objects.Keys));
    }

    [Fact]
    public async Task Delete_document_used_by_an_interview_is_409_and_writes_nothing()
    {
        Guid jobId;
        Guid resumeId;
        await using (var db = Factory.CreateDbContext())
        {
            jobId = await SeedJobDescriptionAsync(db, Hash('a'));
            resumeId = await SeedResumeAsync(db, Hash('b'));
            var jobVersionId = await db.JobDescriptionVersions
                .Where(version => version.JobDescriptionId == jobId)
                .Select(version => version.Id)
                .FirstAsync(Ct);
            var resumeVersionId = await db.ResumeVersions
                .Where(version => version.ResumeId == resumeId)
                .Select(version => version.Id)
                .FirstAsync(Ct);
            await SeedInterviewAsync(
                db,
                InterviewStatuses.Ended,
                jobVersionId: jobVersionId,
                resumeVersionId: resumeVersionId);
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        foreach (var path in new[] { $"/api/v1/job-descriptions/{jobId}", $"/api/v1/resumes/{resumeId}" })
        {
            var response = await ApiClient.SendAsync(client, HttpMethod.Delete, path, token, null);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("DOCUMENT_IN_USE", body.GetProperty("code").GetString());
            Assert.Equal("This document is used by an interview.", body.GetProperty("detail").GetString());
        }

        await using var check = Factory.CreateDbContext();
        Assert.True(await check.JobDescriptions.AnyAsync(Ct));
        Assert.True(await check.Resumes.AnyAsync(Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Single(Storage.Objects); // the resume's own file is untouched
    }

    [Fact]
    public async Task Delete_unknown_document_is_404_and_writes_nothing()
    {
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var job = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/job-descriptions/{Guid.NewGuid()}", token, null);
        var resume = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/resumes/{Guid.NewGuid()}", token, null);

        Assert.Equal(HttpStatusCode.NotFound, job.StatusCode);
        Assert.Equal("JOB_DESCRIPTION_NOT_FOUND", (await ApiClient.ReadJson(job)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, resume.StatusCode);
        Assert.Equal("RESUME_NOT_FOUND", (await ApiClient.ReadJson(resume)).GetProperty("code").GetString());
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Empty(Storage.Objects);
    }

    [Fact]
    public async Task Tombstone_write_failure_is_502_and_keeps_rows()
    {
        Guid jobId;
        Guid resumeId;
        await using (var db = Factory.CreateDbContext())
        {
            jobId = await SeedJobDescriptionAsync(db, Hash('a'));
            resumeId = await SeedResumeAsync(db, Hash('b'));
        }

        Storage.FailWrites = true;
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        foreach (var path in new[] { $"/api/v1/resumes/{resumeId}", $"/api/v1/job-descriptions/{jobId}" })
        {
            var response = await ApiClient.SendAsync(client, HttpMethod.Delete, path, token, null);
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("DELETION_TOMBSTONE_FAILED", body.GetProperty("code").GetString());
            Assert.Equal("Couldn't record the deletion. Try again.", body.GetProperty("detail").GetString());
        }

        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Resumes.AnyAsync(row => row.Id == resumeId, Ct));
        Assert.True(await check.ResumeVersions.AnyAsync(version => version.ResumeId == resumeId, Ct));
        Assert.True(await check.JobDescriptions.AnyAsync(row => row.Id == jobId, Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Single(Storage.Objects); // the resume file is still there
    }

    [Fact]
    public async Task Object_delete_failure_is_502_and_keeps_rows()
    {
        Guid resumeId;
        await using (var db = Factory.CreateDbContext())
        {
            resumeId = await SeedResumeAsync(db, Hash('a'));
            await SeedCacheAsync(db, "resume", Hash('a'));
        }

        Storage.FailDeletes = true;
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/resumes/{resumeId}", token, null);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("DELETION_STORAGE_FAILED", body.GetProperty("code").GetString());
        Assert.Equal("Couldn't delete the files. Try again.", body.GetProperty("detail").GetString());
        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Resumes.AnyAsync(row => row.Id == resumeId, Ct));
        Assert.True(await check.ResumeVersions.AnyAsync(version => version.ResumeId == resumeId, Ct));
        Assert.True(await check.DocumentAnalysisCache.AnyAsync(entry => entry.TextHash == Hash('a'), Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Equal(2, Storage.Objects.Count); // the resume file plus the accepted orphan tombstone
    }
}
