using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.IntegrationTests.Interviews;

// Isolates the shared "api" database per test: no Interview, ledger or consent row leaks between tests.
[Collection("api-interviews")]
public abstract class InterviewTestBase(ApiFactory factory) : IAsyncLifetime
{
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected ApiFactory Factory { get; } = factory;

    protected static GeminiOptions Gemini => new()
    {
        EconomyModelId = "test-economy",
        ReasoningModelId = "test-reasoning",
        LiveModelId = "test-live",
    };

    protected static RateCard RateCard => new(
        new Dictionary<string, RateCardEntry>
        {
            ["test-economy"] = new() { InputPerMillionUsd = 0.1m, OutputPerMillionUsd = 0.2m },
            ["test-reasoning"] = new() { InputPerMillionUsd = 0.3m, OutputPerMillionUsd = 0.4m },
            ["test-live"] = new() { InputPerMillionUsd = 3m, OutputPerMillionUsd = 12m },
        },
        "test-card");

    protected static AiBudgetOptions BudgetOptions => new() { FxPhpPerUsd = 56.5m };

    public async ValueTask InitializeAsync()
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM leaderboard_kudos;
            DELETE FROM leaderboard_follows;
            DELETE FROM leaderboard_blocks;
            DELETE FROM rival_challenges;
            DELETE FROM leaderboard_name_reports;
            DELETE FROM score_events;
            DELETE FROM coding_solution_views;
            DELETE FROM leaderboard_profile_visibility;
            DELETE FROM leaderboard_members;
            DELETE FROM study_workspaces;
            DELETE FROM interview_drill_progress;
            DELETE FROM interview_drill_drafts;
            DELETE FROM prep_bank_progress;
            DELETE FROM project_progress_items;
            DELETE FROM glossary_term_progress;
            DELETE FROM answer_coach_evaluations;
            DELETE FROM review_completions;
            DELETE FROM prep_briefs;
            DELETE FROM coding_attempts;
            DELETE FROM practice_drills;
            DELETE FROM interview_turn_hints;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM learning_recommendation_sources;
            DELETE FROM skill_assessments;
            DELETE FROM learning_recommendations;
            DELETE FROM learning_plan_items;
            DELETE FROM ai_usage_ledger;
            UPDATE app_settings SET theme_preference = 'system',
                monthly_budget_php = 1000, default_duration_minutes = 30,
                ai_consent_at = now(), ai_consent_version = '2026-12-24-leaderboards', ai_consent_withdrawn_at = NULL,
                voice_consent_at = NULL, voice_consent_version = NULL, voice_consent_withdrawn_at = NULL;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    protected static InterviewBudget Budget(AppDbContext db) => new(
        db,
        new UsageLedger(
            db,
            RateCard,
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["AiBudget:FxPhpPerUsd"] = "56.5" })
                .Build(),
            TimeProvider.System),
        BudgetOptions,
        Gemini,
        RateCard,
        TimeProvider.System);

    protected static async Task<Interview> SeedInterviewAsync(
        AppDbContext db,
        string status = InterviewStatuses.Ready,
        Guid? reservationEntryId = null,
        int durationMinutes = 30,
        string? profileKey = null,
        int? versionNumber = null)
    {
        var profile = profileKey is null
            ? await db.CareerProfiles.OrderBy(profile => profile.ProfileKey).FirstAsync(Ct)
            : await db.CareerProfiles.SingleAsync(profile => profile.ProfileKey == profileKey, Ct);
        var version = profileKey is null
            ? await db.CareerProfileVersions
                .FirstAsync(version => version.CareerProfileId == profile.Id, Ct)
            : await db.CareerProfileVersions
                .FirstAsync(
                    version => version.CareerProfileId == profile.Id
                        && version.VersionNumber == (versionNumber ?? profile.CurrentVersionNumber ?? 1),
                    Ct);
        var now = DateTimeOffset.UtcNow;

        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = status,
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
            DurationLimitMinutes = durationMinutes,
            Plan = "{}",
            LastCheckpointAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            ReservationLedgerEntryId = reservationEntryId,
        };

        db.Interviews.Add(interview);
        await db.SaveChangesAsync(Ct);
        return interview;
    }

    protected static Task InsertLedgerRowAsync(
        AppDbContext db,
        Guid id,
        string operationId,
        decimal php,
        DateTimeOffset createdAt,
        string status = "reconciled",
        string taskAlias = "gemini.text.reasoning") =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO ai_usage_ledger (user_id, id, operation_id, task_alias, model_id, fx_php_per_usd,
                estimated_cost_php, reservation_status, rate_card_version, created_at, reconciled_at)
            VALUES ('00000000-0000-0000-0000-000000000001', {id}, {operationId}, {taskAlias}, 'test-reasoning', 56.5, {php}, {status}, 'test-card',
                {createdAt}, CASE WHEN {status} = 'reserved' THEN NULL ELSE {createdAt} END)
            """,
            Ct);

    protected static DateTimeOffset ManilaMonthStart()
    {
        var offset = TimeSpan.FromHours(8);
        var manilaNow = DateTimeOffset.UtcNow.ToOffset(offset);
        return new DateTimeOffset(manilaNow.Year, manilaNow.Month, 1, 0, 0, 0, offset).ToUniversalTime();
    }
}

