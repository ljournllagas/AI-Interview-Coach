using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class DocumentMigrationTests(ApiFactory api)
{
    private const string JobDescriptionId = "0a1b2c3d-0000-0000-0000-000000000001";
    private const string ResumeId = "0a1b2c3d-0000-0000-0000-000000000002";

    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rejects_unknown_analysis_status()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO job_descriptions (user_id, id, status, latest_version_number, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '0a1b2c3d-0000-0000-0000-000000000001', 'active', 1, now(), now());
            INSERT INTO job_description_versions (user_id, id, job_description_id, version_number, raw_text, analysis_status, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '1b2c3d4e-0000-0000-0000-000000000001', '0a1b2c3d-0000-0000-0000-000000000001', 1, 'text', 'done', now(), now())
            """, [], Ct));

        Assert.Equal("23514", exception.SqlState);
    }

    [Fact]
    public async Task Rejects_pending_extraction_status()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO resumes (user_id, id, display_name, status, latest_version_number, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '0a1b2c3d-0000-0000-0000-000000000002', 'CV', 'active', 1, now(), now());
            INSERT INTO resume_versions (user_id, id, resume_id, version_number, r2_object_key, original_file_name, content_type, file_size_bytes, file_hash, analysis_status, extraction_status, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '1b2c3d4e-0000-0000-0000-000000000002', '0a1b2c3d-0000-0000-0000-000000000002', 1, 'resumes/a/b.pdf', 'CV.pdf', 'application/pdf', 10, 'hash', 'pending', 'pending', now(), now())
            """, [], Ct));

        Assert.Equal("23514", exception.SqlState);
    }

    [Fact]
    public async Task Rejects_duplicate_upload_id()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO resumes (user_id, id, display_name, status, latest_version_number, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '0a1b2c3d-0000-0000-0000-000000000002', 'CV', 'active', 2, now(), now());
            INSERT INTO resume_versions (user_id, id, resume_id, version_number, r2_object_key, original_file_name, content_type, file_size_bytes, file_hash, analysis_status, extraction_status, upload_id, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '1b2c3d4e-0000-0000-0000-000000000002', '0a1b2c3d-0000-0000-0000-000000000002', 1, 'resumes/a/b.pdf', 'CV.pdf', 'application/pdf', 10, 'hash', 'pending', 'completed', '0a1b2c3d-0000-0000-0000-000000000003', now(), now());
            INSERT INTO resume_versions (user_id, id, resume_id, version_number, r2_object_key, original_file_name, content_type, file_size_bytes, file_hash, analysis_status, extraction_status, upload_id, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '1b2c3d4e-0000-0000-0000-000000000003', '0a1b2c3d-0000-0000-0000-000000000002', 2, 'resumes/a/c.pdf', 'CV.pdf', 'application/pdf', 10, 'hash', 'pending', 'completed', '0a1b2c3d-0000-0000-0000-000000000003', now(), now())
            """, [], Ct));

        Assert.Equal("23505", exception.SqlState);
    }

    [Fact]
    public async Task Rejects_duplicate_cache_key()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO document_analysis_cache (user_id, kind, text_hash, parser_version, prompt_version, model_id, analysis, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', 'job_description', 'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad', 'paste-1', 'jd-analysis-1', 'test-model', '[]'::jsonb, now(), now());
            INSERT INTO document_analysis_cache (user_id, kind, text_hash, parser_version, prompt_version, model_id, analysis, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', 'job_description', 'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad', 'paste-1', 'jd-analysis-1', 'test-model', '[]'::jsonb, now(), now())
            """, [], Ct));

        Assert.Equal("23505", exception.SqlState);
    }

    [Fact]
    public async Task Allows_null_title_and_null_analysis()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO job_descriptions (user_id, id, status, latest_version_number, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '0a1b2c3d-0000-0000-0000-000000000001', 'active', 1, now(), now());
            INSERT INTO job_description_versions (user_id, id, job_description_id, version_number, raw_text, analysis, analysis_status, text_hash, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '1b2c3d4e-0000-0000-0000-000000000001', '0a1b2c3d-0000-0000-0000-000000000001', 1, 'text', NULL, 'pending', 'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad', now(), now())
            """, [], Ct);

        var job = await db.JobDescriptions
            .AsNoTracking()
            .SingleAsync(job => job.Id == new Guid(JobDescriptionId), Ct);
        var version = await db.JobDescriptionVersions
            .AsNoTracking()
            .SingleAsync(version => version.JobDescriptionId == new Guid(JobDescriptionId), Ct);

        Assert.Null(job.Title);
        Assert.Null(version.Analysis);
    }

    [Fact]
    public async Task Allows_many_null_upload_ids()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO resumes (user_id, id, display_name, status, latest_version_number, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '0a1b2c3d-0000-0000-0000-000000000002', 'CV', 'active', 2, now(), now());
            INSERT INTO resume_versions (user_id, id, resume_id, version_number, r2_object_key, original_file_name, content_type, file_size_bytes, file_hash, analysis_status, extraction_status, upload_id, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '1b2c3d4e-0000-0000-0000-000000000002', '0a1b2c3d-0000-0000-0000-000000000002', 1, 'resumes/a/b.pdf', 'CV.pdf', 'application/pdf', 10, 'hash', 'pending', 'completed', NULL, now(), now());
            INSERT INTO resume_versions (user_id, id, resume_id, version_number, r2_object_key, original_file_name, content_type, file_size_bytes, file_hash, analysis_status, extraction_status, upload_id, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', '1b2c3d4e-0000-0000-0000-000000000003', '0a1b2c3d-0000-0000-0000-000000000002', 2, 'resumes/a/c.pdf', 'CV.pdf', 'application/pdf', 10, 'hash', 'pending', 'completed', NULL, now(), now())
            """, [], Ct);

        var versions = await db.ResumeVersions
            .AsNoTracking()
            .CountAsync(version => version.ResumeId == new Guid(ResumeId), Ct);

        Assert.Equal(2, versions);
    }
}
