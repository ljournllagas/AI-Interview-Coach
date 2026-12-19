using InterviewCoach.Api.Testing;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Api.Endpoints;

public static class TestResetEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/test/reset", Reset).AllowAnonymous();
    }

    private static async Task<IResult> Reset(
        AppDbContext db,
        InMemoryTestDocumentStorage storage,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db.PracticeDrills.ExecuteDeleteAsync(cancellationToken);
        await db.PrepBriefs.ExecuteDeleteAsync(cancellationToken);
        await db.StudyWorkspaces.ExecuteDeleteAsync(cancellationToken);
        await db.SkillAssessments.ExecuteDeleteAsync(cancellationToken);
        await db.CodingAttempts.ExecuteDeleteAsync(cancellationToken);
        await db.LearningPlanItems.ExecuteDeleteAsync(cancellationToken);
        await db.LearningRecommendationSources.ExecuteDeleteAsync(cancellationToken);
        await db.LearningRecommendations.ExecuteDeleteAsync(cancellationToken);
        await db.Interviews.ExecuteDeleteAsync(cancellationToken);
        await db.JobDescriptions.ExecuteDeleteAsync(cancellationToken);
        await db.Resumes.ExecuteDeleteAsync(cancellationToken);
        await db.DocumentAnalysisCache.ExecuteDeleteAsync(cancellationToken);
        await db.DeletionTombstones.ExecuteDeleteAsync(cancellationToken);
        await db.AuditEvents.ExecuteDeleteAsync(cancellationToken);
        await db.AiUsageLedger.ExecuteDeleteAsync(cancellationToken);

        var settings = await db.AppSettings.SingleAsync(cancellationToken);
        settings.ThemePreference = "system";
        settings.MonthlyBudgetPhp = 1000m;
        settings.DefaultDurationMinutes = 30;
        settings.AiConsentAt = null;
        settings.AiConsentVersion = null;
        settings.AiConsentWithdrawnAt = null;
        settings.VoiceConsentAt = null;
        settings.VoiceConsentVersion = null;
        settings.VoiceConsentWithdrawnAt = null;
        settings.UpdatedAt = now;

        var profile = await db.DeveloperProfiles.SingleAsync(cancellationToken);
        profile.DisplayName = null;
        profile.CurrentRole = null;
        profile.YearsExperience = null;
        profile.DefaultCareerProfileKey = null;
        profile.DefaultTargetLevel = null;
        profile.UpdatedAt = now;

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        storage.Reset();
        return Results.NoContent();
    }
}
