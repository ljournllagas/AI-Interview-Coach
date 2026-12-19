using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class ProgressMigrationTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Progress_tables_have_columns_indexes_and_checks()
    {
        await using var db = factory.CreateDbContext();

        var skillColumns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE table_name = 'skill_assessments' AND column_name IN
              ('interview_id','turn_id','career_profile_id','skill_id','competency_key','source',
               'proficiency','confidence','evidence','explanation','assessed_at','created_at')
            """).ToListAsync(Ct);
        Assert.Equal(12, skillColumns.Count);

        var recommendationColumns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE table_name = 'learning_recommendations' AND column_name IN
              ('career_profile_id','competency_key','skill_id','dedupe_key','title','activity','rationale',
               'recurrence_count','status','source_interview_id','last_source_interview_id',
               'created_at','updated_at','completed_at')
            """).ToListAsync(Ct);
        Assert.Equal(14, recommendationColumns.Count);

        var sourceColumns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE table_name = 'learning_recommendation_sources' AND column_name IN
              ('recommendation_id','interview_id','created_at')
            """).ToListAsync(Ct);
        Assert.Equal(3, sourceColumns.Count);

        var metadata = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || is_nullable || ':' || coalesce(character_maximum_length::text, '') || ':' || data_type
            FROM information_schema.columns
            WHERE (table_name = 'skill_assessments' AND column_name IN ('source','proficiency','confidence','competency_key'))
               OR (table_name = 'learning_recommendations' AND column_name IN ('dedupe_key','title','status','competency_key'))
            """).ToListAsync(Ct);
        Assert.Contains("source:NO:10:character varying", metadata);
        Assert.Contains("proficiency:NO:20:character varying", metadata);
        Assert.Contains("confidence:YES:20:character varying", metadata);
        Assert.Contains("competency_key:YES:120:character varying", metadata);
        Assert.Contains("dedupe_key:NO:64:character", metadata);
        Assert.Contains("title:NO:160:character varying", metadata);
        Assert.Contains("status:NO:20:character varying", metadata);

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname IN (
              'ck_skill_assessments_source','ck_skill_assessments_proficiency','ck_skill_assessments_confidence',
              'ck_skill_assessments_shape','ck_learning_recommendations_recurrence_count',
              'ck_learning_recommendations_status')
            """).ToListAsync(Ct);
        Assert.Equal(6, checks.Count);
        var checksByKey = checks.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("'ai'", checksByKey["ck_skill_assessments_source"]);
        Assert.Contains("'manual'", checksByKey["ck_skill_assessments_source"]);
        Assert.Contains("'beginner'", checksByKey["ck_skill_assessments_proficiency"]);
        Assert.Contains("'expert'", checksByKey["ck_skill_assessments_proficiency"]);
        Assert.Contains("'low'", checksByKey["ck_skill_assessments_confidence"]);
        Assert.Contains("'high'", checksByKey["ck_skill_assessments_confidence"]);
        Assert.Contains("explanation IS NULL", checksByKey["ck_skill_assessments_shape"]);
        Assert.Contains("interview_id IS NULL", checksByKey["ck_skill_assessments_shape"]);
        Assert.Contains("recurrence_count >= 1", checksByKey["ck_learning_recommendations_recurrence_count"]);
        Assert.Contains("'completed'", checksByKey["ck_learning_recommendations_status"]);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename IN ('skill_assessments','learning_recommendations','learning_recommendation_sources')
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(
            value => value.Split(':')[0],
            value => value);

        Assert.Contains("UNIQUE", indexesByKey["ux_skill_assessments_turn_skill"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(turn_id, skill_id)", indexesByKey["ux_skill_assessments_turn_skill"]);
        Assert.Contains("WHERE (turn_id IS NOT NULL)", indexesByKey["ux_skill_assessments_turn_skill"]);
        Assert.Contains("(career_profile_id, skill_id, assessed_at DESC)", indexesByKey["ix_skill_assessments_profile_skill_assessed"]);
        Assert.Contains("(interview_id)", indexesByKey["ix_skill_assessments_interview_id"]);
        Assert.Contains("UNIQUE", indexesByKey["ux_learning_recommendations_profile_dedupe"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(user_id, career_profile_id, dedupe_key)", indexesByKey["ux_learning_recommendations_profile_dedupe"]);
        Assert.Contains(
            "(career_profile_id, status, recurrence_count DESC, updated_at DESC)",
            indexesByKey["ix_learning_recommendations_profile_status"]);

        var sourcePrimaryKey = await db.Database.SqlQuery<string>($"""
            SELECT pg_get_constraintdef(oid) FROM pg_constraint
            WHERE conname = 'pk_learning_recommendation_sources'
            """).ToListAsync(Ct);
        var primaryKey = Assert.Single(sourcePrimaryKey);
        Assert.Contains("(recommendation_id, interview_id)", primaryKey);

        var defaults = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || column_default FROM information_schema.columns
            WHERE table_name = 'learning_recommendations' AND column_name IN ('recurrence_count','status')
            """).ToListAsync(Ct);
        Assert.Contains(defaults, value => value.StartsWith("recurrence_count:1", StringComparison.Ordinal));
        Assert.Contains(defaults, value => value.Contains("'active'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Learning_plan_table_has_columns_indexes_check_and_restrict_fk()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE table_name = 'learning_plan_items' AND column_name IN
              ('id','career_profile_id','competency_key','status','created_at','updated_at','completed_at')
            """).ToListAsync(Ct);
        Assert.Equal(7, columns.Count);

        var metadata = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || is_nullable || ':' || coalesce(character_maximum_length::text, '') || ':' || data_type
            FROM information_schema.columns
            WHERE table_name = 'learning_plan_items'
              AND column_name IN ('competency_key','status','completed_at')
            """).ToListAsync(Ct);
        Assert.Contains("competency_key:NO:120:character varying", metadata);
        Assert.Contains("status:NO:20:character varying", metadata);
        Assert.Contains("completed_at:YES::timestamp with time zone", metadata);

        var defaults = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || column_default FROM information_schema.columns
            WHERE table_name = 'learning_plan_items' AND column_name IN ('id','status')
            """).ToListAsync(Ct);
        Assert.Contains(defaults, value => value.StartsWith("id:gen_random_uuid()", StringComparison.Ordinal));
        Assert.Contains(defaults, value => value.StartsWith("status:'active'", StringComparison.Ordinal));

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname = 'ck_learning_plan_items_status'
            """).ToListAsync(Ct);
        var check = Assert.Single(checks);
        Assert.Contains("'active'", check);
        Assert.Contains("'completed'", check);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'learning_plan_items'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("UNIQUE", indexesByKey["ux_learning_plan_items_profile_competency"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(user_id, career_profile_id, competency_key)", indexesByKey["ux_learning_plan_items_profile_competency"]);
        Assert.Contains("(career_profile_id, status)", indexesByKey["ix_learning_plan_items_profile_status"]);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'learning_plan_items'
            """).ToListAsync(Ct);
        Assert.Contains("learning_plan_items->career_profiles:RESTRICT", fks);
    }

    [Fact]
    public async Task Progress_foreign_keys_have_the_expected_delete_rules()
    {
        await using var db = factory.CreateDbContext();

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name IN ('skill_assessments','learning_recommendations','learning_recommendation_sources')
            """).ToListAsync(Ct);

        Assert.Equal(13, fks.Count);
        Assert.Contains("skill_assessments->users:CASCADE", fks);
        Assert.Contains("learning_recommendations->users:CASCADE", fks);
        Assert.Contains("learning_recommendation_sources->users:CASCADE", fks);
        Assert.Contains("skill_assessments->interviews:CASCADE", fks);
        Assert.Contains("skill_assessments->interview_turns:CASCADE", fks);
        Assert.Contains("skill_assessments->career_profiles:RESTRICT", fks);
        Assert.Contains("skill_assessments->skill_catalog:RESTRICT", fks);
        Assert.Contains("learning_recommendations->career_profiles:RESTRICT", fks);
        Assert.Contains("learning_recommendations->skill_catalog:SET NULL", fks);
        Assert.Contains("learning_recommendations->interviews:SET NULL", fks);
        Assert.Contains("learning_recommendation_sources->learning_recommendations:CASCADE", fks);
        Assert.Contains("learning_recommendation_sources->interviews:CASCADE", fks);
        Assert.Equal(2, fks.Count(value => value == "learning_recommendations->interviews:SET NULL"));
    }

    [Fact]
    public async Task Deleting_an_interview_keeps_manual_assessments_and_recommendations()
    {
        Guid interviewId;
        Guid turnId;
        Guid aiAssessmentId;
        Guid manualAssessmentId;
        Guid recommendationId;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var version = await db.CareerProfileVersions.SingleAsync(
                row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber,
                Ct);
            var skillId = await db.SkillCatalog.AsNoTracking().Select(row => row.Id).FirstAsync(Ct);
            var now = DateTimeOffset.UtcNow;
            interviewId = Guid.NewGuid();
            turnId = Guid.NewGuid();
            aiAssessmentId = Guid.NewGuid();
            manualAssessmentId = Guid.NewGuid();
            recommendationId = Guid.NewGuid();
            var interview = new Interview
            {
                Id = interviewId,
                Status = InterviewStatuses.Ended,
                CareerProfileKey = profile.ProfileKey,
                CareerProfileId = profile.Id,
                CareerProfileVersionId = version.Id,
                ProfileVersionNumber = version.VersionNumber,
                RubricVersion = version.RubricVersion,
                Mode = InterviewModes.Interview,
                Channel = InterviewChannels.Text,
                TargetLevel = InterviewTargetLevels.Mid,
                StartingLevel = InterviewTargetLevels.Mid,
                TargetRoleTitle = "Engineer",
                DurationLimitMinutes = 30,
                Plan = "{}",
                EndedAt = now,
                LastCheckpointAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Interviews.Add(interview);
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = interviewId,
                Sequence = 1,
                Question = "Question?",
                Answer = "Answer.",
                CompetencyKey = "dotnet.async-concurrency",
                QuestionType = "concept",
                CreatedAt = now,
                AnsweredAt = now,
            });
            db.SkillAssessments.AddRange(
                new SkillAssessment
                {
                    Id = aiAssessmentId,
                    InterviewId = interviewId,
                    TurnId = turnId,
                    CareerProfileId = profile.Id,
                    SkillId = skillId,
                    CompetencyKey = "dotnet.async-concurrency",
                    Source = "ai",
                    Proficiency = "intermediate",
                    Confidence = "medium",
                    Evidence = "Evidence.",
                    AssessedAt = now,
                    CreatedAt = now,
                },
                new SkillAssessment
                {
                    Id = manualAssessmentId,
                    CareerProfileId = profile.Id,
                    SkillId = skillId,
                    Source = "manual",
                    Proficiency = "advanced",
                    Explanation = "Manual override.",
                    AssessedAt = now,
                    CreatedAt = now,
                });
            db.LearningRecommendations.Add(new LearningRecommendation
            {
                Id = recommendationId,
                CareerProfileId = profile.Id,
                CompetencyKey = "dotnet.async-concurrency",
                SkillId = skillId,
                DedupeKey = new string('c', 64),
                Title = "Keep this recommendation",
                Activity = "Activity.",
                Rationale = "Rationale.",
                RecurrenceCount = 1,
                Status = "active",
                SourceInterviewId = interviewId,
                LastSourceInterviewId = interviewId,
                CreatedAt = now,
                UpdatedAt = now,
            });
            db.LearningRecommendationSources.Add(new LearningRecommendationSource
            {
                RecommendationId = recommendationId,
                InterviewId = interviewId,
                CreatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
        }

        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var interview = await db.Interviews.SingleAsync(row => row.Id == interviewId, Ct);
                db.Interviews.Remove(interview);
                await db.SaveChangesAsync(Ct);
            }

            await using var check = factory.CreateDbContext();
            Assert.False(await check.SkillAssessments.AnyAsync(row => row.Id == aiAssessmentId, Ct));
            Assert.True(await check.SkillAssessments.AnyAsync(row => row.Id == manualAssessmentId, Ct));
            Assert.False(await check.LearningRecommendationSources.AnyAsync(row => row.InterviewId == interviewId, Ct));
            var recommendation = await check.LearningRecommendations.SingleAsync(row => row.Id == recommendationId, Ct);
            Assert.Null(recommendation.SourceInterviewId);
            Assert.Null(recommendation.LastSourceInterviewId);
            Assert.Equal("Keep this recommendation", recommendation.Title);
        }
        finally
        {
            await using var cleanup = factory.CreateDbContext();
            await cleanup.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM learning_recommendation_sources WHERE recommendation_id = {recommendationId};
                DELETE FROM skill_assessments WHERE id IN ({aiAssessmentId}, {manualAssessmentId});
                DELETE FROM learning_recommendations WHERE id = {recommendationId};
                """,
                Ct);
        }
    }
}
