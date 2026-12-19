using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

// Materializes report recommendations with the caller's transaction and no unique-violation catching.
public sealed partial class LearningRecommendationWriter(AppDbContext db)
{
    public async Task RecordAsync(
        Interview interview,
        IReadOnlyList<ReportRecommendationView> recommendations,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (recommendations.Count == 0)
        {
            return;
        }

        var skillIds = await SkillIdsAsync(interview, recommendations, ct);
        foreach (var recommendation in recommendations)
        {
            var dedupeKey = DedupeKey(recommendation);
            var skillId = recommendation.SkillKey is not null
                && skillIds.TryGetValue(recommendation.SkillKey, out var mappedSkillId)
                    ? mappedSkillId
                    : (Guid?)null;
            var row = await UpsertAsync(interview, recommendation, dedupeKey, skillId, now, ct);
            if (row.Inserted)
            {
                await InsertSourceAsync(row.Id, interview.Id, now, ct);
                continue;
            }

            var sourceAdded = await InsertSourceAsync(row.Id, interview.Id, now, ct);
            if (sourceAdded == 0)
            {
                continue;
            }

            await UpdateRecurringAsync(
                row.Id,
                interview.Id,
                recommendation,
                skillId,
                now,
                ct);
        }
    }

    public static string DedupeKey(ReportRecommendationView recommendation)
    {
        ArgumentNullException.ThrowIfNull(recommendation);
        var competencyKey = recommendation.CompetencyKey.Trim().ToLowerInvariant();
        var skillKey = (recommendation.SkillKey ?? string.Empty).Trim().ToLowerInvariant();
        var title = Whitespace().Replace(recommendation.Title.Trim(), " ").ToLowerInvariant();
        var bytes = Encoding.UTF8.GetBytes($"{competencyKey}\n{skillKey}\n{title}");
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    private async Task<Dictionary<string, Guid>> SkillIdsAsync(
        Interview interview,
        IReadOnlyList<ReportRecommendationView> recommendations,
        CancellationToken ct)
    {
        if (!recommendations.Any(recommendation => recommendation.SkillKey is not null))
        {
            return new Dictionary<string, Guid>(StringComparer.Ordinal);
        }

        var rows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == interview.CareerProfileVersionId
                && skill.Status == "active"
            select new { skill.SkillKey, skill.Id }).Distinct().ToListAsync(ct);
        var result = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            result.TryAdd(row.SkillKey, row.Id);
        }

        return result;
    }

    private async Task<UpsertRow> UpsertAsync(
        Interview interview,
        ReportRecommendationView recommendation,
        string dedupeKey,
        Guid? skillId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var userId = db.RequireUserId();
        var rows = skillId is { } mappedSkillId
            ? await db.Database.SqlQuery<UpsertRow>($"""
                INSERT INTO learning_recommendations (
                    id, user_id, career_profile_id, competency_key, skill_id, dedupe_key, title, activity, rationale,
                    recurrence_count, status, source_interview_id, last_source_interview_id,
                    created_at, updated_at, completed_at)
                VALUES (
                    {id}, {userId}, {interview.CareerProfileId}, {recommendation.CompetencyKey}, {mappedSkillId},
                    {dedupeKey}, {recommendation.Title}, {recommendation.Activity}, {recommendation.Rationale},
                    1, 'active', {interview.Id}, {interview.Id}, {now}, {now}, NULL)
                ON CONFLICT (user_id, career_profile_id, dedupe_key)
                DO UPDATE SET id = learning_recommendations.id
                RETURNING id AS "Id", (xmax = 0) AS "Inserted"
                """).ToListAsync(ct)
            : await db.Database.SqlQuery<UpsertRow>($"""
                INSERT INTO learning_recommendations (
                    id, user_id, career_profile_id, competency_key, skill_id, dedupe_key, title, activity, rationale,
                    recurrence_count, status, source_interview_id, last_source_interview_id,
                    created_at, updated_at, completed_at)
                VALUES (
                    {id}, {userId}, {interview.CareerProfileId}, {recommendation.CompetencyKey}, NULL,
                    {dedupeKey}, {recommendation.Title}, {recommendation.Activity}, {recommendation.Rationale},
                    1, 'active', {interview.Id}, {interview.Id}, {now}, {now}, NULL)
                ON CONFLICT (user_id, career_profile_id, dedupe_key)
                DO UPDATE SET id = learning_recommendations.id
                RETURNING id AS "Id", (xmax = 0) AS "Inserted"
                """).ToListAsync(ct);
        return rows.Single();
    }

    private Task<int> InsertSourceAsync(
        Guid recommendationId,
        Guid interviewId,
        DateTimeOffset now,
        CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO learning_recommendation_sources (user_id, recommendation_id, interview_id, created_at)
            VALUES ({db.RequireUserId()}, {recommendationId}, {interviewId}, {now})
            ON CONFLICT (recommendation_id, interview_id) DO NOTHING
            """,
            ct);

    private async Task UpdateRecurringAsync(
        Guid recommendationId,
        Guid interviewId,
        ReportRecommendationView recommendation,
        Guid? skillId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (skillId is { } mappedSkillId)
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE learning_recommendations
                SET title = {recommendation.Title}, activity = {recommendation.Activity},
                    rationale = {recommendation.Rationale}, skill_id = {mappedSkillId},
                    updated_at = {now}, last_source_interview_id = {interviewId},
                    recurrence_count = recurrence_count + 1,
                    status = 'active', completed_at = NULL
                WHERE id = {recommendationId} AND user_id = {db.RequireUserId()}
                """,
                ct);
        }
        else
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE learning_recommendations
                SET title = {recommendation.Title}, activity = {recommendation.Activity},
                    rationale = {recommendation.Rationale}, skill_id = NULL,
                    updated_at = {now}, last_source_interview_id = {interviewId},
                    recurrence_count = recurrence_count + 1,
                    status = 'active', completed_at = NULL
                WHERE id = {recommendationId} AND user_id = {db.RequireUserId()}
                """,
                ct);
        }
    }

    private sealed class UpsertRow
    {
        public Guid Id { get; set; }

        public bool Inserted { get; set; }
    }
}
