using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class CareerProfileMigrationTests(ApiFactory api)
{
    private const string ProfileId = "11111111-1111-1111-1111-111111111111";
    private const string VersionId = "22222222-2222-2222-2222-222222222222";
    private const string CompetencyId = "33333333-3333-3333-3333-333333333333";
    private const string ProfileCompetencyId = "44444444-4444-4444-4444-444444444444";
    private const string SkillId = "55555555-5555-5555-5555-555555555555";

    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rejects_unknown_lifecycle_status()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO career_profiles (id, profile_key, display_name, description, lifecycle_status, created_at, updated_at)
            VALUES ('11111111-1111-1111-1111-111111111111', 'test-profile', 'Test Profile', 'Description', 'draft', now(), now())
            """, [], Ct));

        Assert.Equal("23514", exception.SqlState);
    }

    [Fact]
    public async Task Rejects_coverage_weight_above_one()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO career_profiles (id, profile_key, display_name, description, lifecycle_status, created_at, updated_at)
            VALUES ('11111111-1111-1111-1111-111111111111', 'test-profile', 'Test Profile', 'Description', 'active', now(), now());
            INSERT INTO career_profile_versions (id, career_profile_id, version_number, status, display_name, description, question_blueprint, rubric_definition, rubric_version, coding_capabilities, content_hash, published_at, created_at)
            VALUES ('22222222-2222-2222-2222-222222222222', '11111111-1111-1111-1111-111111111111', 1, 'published', 'Test Profile', 'Description', 'null'::jsonb, 'null'::jsonb, '1', 'null'::jsonb, 'hash', now(), now());
            INSERT INTO career_competencies (id, competency_key, display_name, category, description, created_at)
            VALUES ('33333333-3333-3333-3333-333333333333', 'test.competency', 'Competency', 'Category', 'Description', now());
            INSERT INTO profile_competencies (id, career_profile_version_id, competency_id, sort_order, coverage_weight, level_expectations, scenario_seeds)
            VALUES ('44444444-4444-4444-4444-444444444444', '22222222-2222-2222-2222-222222222222', '33333333-3333-3333-3333-333333333333', 0, 1.5, 'null'::jsonb, 'null'::jsonb)
            """, [], Ct));

        Assert.Equal("23514", exception.SqlState);
    }

    [Fact]
    public async Task Rejects_duplicate_version_number()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO career_profiles (id, profile_key, display_name, description, lifecycle_status, created_at, updated_at)
            VALUES ('11111111-1111-1111-1111-111111111111', 'test-profile', 'Test Profile', 'Description', 'active', now(), now());
            INSERT INTO career_profile_versions (id, career_profile_id, version_number, status, display_name, description, question_blueprint, rubric_definition, rubric_version, coding_capabilities, content_hash, published_at, created_at)
            VALUES ('22222222-2222-2222-2222-222222222222', '11111111-1111-1111-1111-111111111111', 1, 'published', 'Test Profile', 'Description', 'null'::jsonb, 'null'::jsonb, '1', 'null'::jsonb, 'hash-1', now(), now());
            INSERT INTO career_profile_versions (id, career_profile_id, version_number, status, display_name, description, question_blueprint, rubric_definition, rubric_version, coding_capabilities, content_hash, published_at, created_at)
            VALUES ('99999999-9999-9999-9999-999999999999', '11111111-1111-1111-1111-111111111111', 1, 'published', 'Test Profile', 'Description', 'null'::jsonb, 'null'::jsonb, '1', 'null'::jsonb, 'hash-2', now(), now())
            """, [], Ct));

        Assert.Equal("23505", exception.SqlState);
    }

    [Fact]
    public async Task Deleting_profile_competency_cascades_to_its_skills_only()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO career_profiles (id, profile_key, display_name, description, lifecycle_status, created_at, updated_at)
            VALUES ('11111111-1111-1111-1111-111111111111', 'test-profile', 'Test Profile', 'Description', 'active', now(), now());
            INSERT INTO career_profile_versions (id, career_profile_id, version_number, status, display_name, description, question_blueprint, rubric_definition, rubric_version, coding_capabilities, content_hash, published_at, created_at)
            VALUES ('22222222-2222-2222-2222-222222222222', '11111111-1111-1111-1111-111111111111', 1, 'published', 'Test Profile', 'Description', 'null'::jsonb, 'null'::jsonb, '1', 'null'::jsonb, 'hash', now(), now());
            INSERT INTO career_competencies (id, competency_key, display_name, category, description, created_at)
            VALUES ('33333333-3333-3333-3333-333333333333', 'test.competency', 'Competency', 'Category', 'Description', now());
            INSERT INTO profile_competencies (id, career_profile_version_id, competency_id, sort_order, coverage_weight, level_expectations, scenario_seeds)
            VALUES ('44444444-4444-4444-4444-444444444444', '22222222-2222-2222-2222-222222222222', '33333333-3333-3333-3333-333333333333', 0, 0.5, 'null'::jsonb, 'null'::jsonb);
            INSERT INTO skill_catalog (id, skill_key, display_name, category, origin, created_at)
            VALUES ('55555555-5555-5555-5555-555555555555', 'test-skill', 'Test Skill', 'Category', 'predefined', now());
            INSERT INTO profile_competency_skills (profile_competency_id, skill_id, relevance_weight)
            VALUES ('44444444-4444-4444-4444-444444444444', '55555555-5555-5555-5555-555555555555', 0.5)
            """,
            [],
            Ct);

        await db.Database.ExecuteSqlRawAsync(
            "DELETE FROM profile_competencies WHERE id = '44444444-4444-4444-4444-444444444444'",
            [],
            Ct);

        var mappings = await db.Database
            .SqlQuery<long>($"SELECT count(*) FROM profile_competency_skills WHERE profile_competency_id = '44444444-4444-4444-4444-444444444444'")
            .ToListAsync(Ct);
        var skills = await db.Database
            .SqlQuery<long>($"SELECT count(*) FROM skill_catalog WHERE id = '55555555-5555-5555-5555-555555555555'")
            .ToListAsync(Ct);

        Assert.Equal(0, Assert.Single(mappings));
        Assert.Equal(1, Assert.Single(skills));
    }

    [Fact]
    public async Task Skill_status_defaults_to_active()
    {
        await using var db = api.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO skill_catalog (id, skill_key, display_name, category, origin, created_at)
            VALUES ('55555555-5555-5555-5555-555555555555', 'test-skill', 'Test Skill', 'Category', 'predefined', now())
            """,
            [],
            Ct);

        var statuses = await db.Database
            .SqlQuery<string>($"SELECT status FROM skill_catalog WHERE id = '55555555-5555-5555-5555-555555555555'")
            .ToListAsync(Ct);

        Assert.Equal("active", Assert.Single(statuses));
    }
}
