using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.AnswerCoach;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.Infrastructure.AnswerCoach;

public sealed class AnswerCoachService(
    AppDbContext db,
    IServiceScopeFactory scopes,
    SettingsService settings,
    TimeProvider clock,
    PrepBankQueries prepBanks)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private const int KeptAttempts = 20;

    public async Task<DocumentOutcome<IReadOnlyList<AnswerCoachEvaluationView>>> ListAsync(CancellationToken ct)
    {
        var rows = await db.AnswerCoachEvaluations.AsNoTracking().ToListAsync(ct);
        var views = new List<AnswerCoachEvaluationView>();
        foreach (var row in rows
            .OrderBy(row => row.Source, StringComparer.Ordinal)
            .ThenBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.SourceItemId, StringComparer.Ordinal))
        {
            if (TryReadFeedback(row.Evaluation, out var feedback))
            {
                views.Add(View(row, feedback));
            }
        }

        return Ok<IReadOnlyList<AnswerCoachEvaluationView>>(views);
    }

    public async Task<DocumentOutcome<AnswerCoachEvaluationView>> EvaluatePrepBankAsync(
        string profileKey,
        string questionId,
        AnswerCoachAnswerInput? input,
        CancellationToken ct)
    {
        var bank = await prepBanks.GetAsync(profileKey, ct);
        if (bank is null)
        {
            return Failed<AnswerCoachEvaluationView>(AnswerCoachErrors.CareerProfileNotFound);
        }

        var item = bank.Items.FirstOrDefault(
            candidate => string.Equals(candidate.Id, questionId, StringComparison.Ordinal));
        if (item is null)
        {
            return Invalid<AnswerCoachEvaluationView>("questionId", "Choose an interview prep question.");
        }

        var versionId = await ResolvePublishedVersionIdAsync(
            profileKey,
            versionNumber => versionNumber == bank.ProfileVersion,
            ct);
        if (versionId is null)
        {
            return Failed<AnswerCoachEvaluationView>(AnswerCoachErrors.CareerProfileNotFound);
        }

        var competencyDisplayName = string.IsNullOrWhiteSpace(item.CompetencyDisplayName)
            ? item.CompetencyKey
            : item.CompetencyDisplayName;
        var target = new EvaluationTarget(
            AnswerCoachSources.PrepBank,
            bank.ProfileKey,
            bank.ProfileVersion,
            versionId.Value,
            item.Id,
            item.CompetencyKey,
            competencyDisplayName,
            item.Question,
            item.Level,
            item.Level,
            AnswerCoachSources.PrepBank,
            NormalizeQuestion: false);
        return await EvaluateAsync(target, input?.AnswerId, input?.Answer, null, ct);
    }

    public async Task<DocumentOutcome<AnswerCoachEvaluationView>> EvaluateInterviewDrillAsync(
        string profileKey,
        string drillId,
        InterviewDrillAnswerCoachInput? input,
        CancellationToken ct)
    {
        if (!InterviewDrillCatalog.HasProfile(profileKey))
        {
            return Failed<AnswerCoachEvaluationView>(AnswerCoachErrors.CareerProfileNotFound);
        }

        var entry = InterviewDrillCatalog.Find(profileKey, drillId);
        if (entry is null)
        {
            return Invalid<AnswerCoachEvaluationView>("drillId", "Choose an interview drill.");
        }

        var version = await ResolveCurrentPublishedVersionAsync(profileKey, ct);
        if (version is null)
        {
            return Failed<AnswerCoachEvaluationView>(AnswerCoachErrors.CareerProfileNotFound);
        }

        var competencyDisplayName = await ResolveCompetencyDisplayNameAsync(
            version.Value.Id,
            entry.CompetencyKey,
            ct);
        var target = new EvaluationTarget(
            AnswerCoachSources.InterviewDrill,
            profileKey,
            version.Value.VersionNumber,
            version.Value.Id,
            drillId,
            entry.CompetencyKey,
            competencyDisplayName,
            string.Empty,
            "ai_assessed",
            "mid",
            AnswerCoachSources.InterviewDrill,
            NormalizeQuestion: true);
        return await EvaluateAsync(target, input?.AnswerId, input?.Answer, input?.Question, ct);
    }

    private async Task<Guid?> ResolvePublishedVersionIdAsync(
        string profileKey,
        Func<int, bool> matchesVersion,
        CancellationToken ct)
    {
        var rows = await (
            from profile in db.CareerProfiles.AsNoTracking()
            join version in db.CareerProfileVersions.AsNoTracking()
                on profile.Id equals version.CareerProfileId
            where profile.ProfileKey == profileKey
                && profile.LifecycleStatus == "active"
                && version.Status == "published"
            select new { version.Id, version.VersionNumber }).ToListAsync(ct);
        return rows.FirstOrDefault(row => matchesVersion(row.VersionNumber))?.Id;
    }

    private async Task<(Guid Id, int VersionNumber)?> ResolveCurrentPublishedVersionAsync(
        string profileKey,
        CancellationToken ct)
    {
        var rows = await (
            from profile in db.CareerProfiles.AsNoTracking()
            join version in db.CareerProfileVersions.AsNoTracking()
                on profile.Id equals version.CareerProfileId
            where profile.ProfileKey == profileKey
                && profile.LifecycleStatus == "active"
                && profile.CurrentVersionNumber != null
                && version.VersionNumber == profile.CurrentVersionNumber
                && version.Status == "published"
            select new { version.Id, version.VersionNumber }).ToListAsync(ct);
        if (rows.Count == 0)
        {
            return null;
        }

        return (rows[0].Id, rows[0].VersionNumber);
    }

    private async Task<string> ResolveCompetencyDisplayNameAsync(
        Guid profileVersionId,
        string competencyKey,
        CancellationToken ct)
    {
        var displayName = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profileCompetency.CareerProfileVersionId == profileVersionId
                && competency.CompetencyKey == competencyKey
            select competency.DisplayName).FirstOrDefaultAsync(ct);
        return string.IsNullOrWhiteSpace(displayName) ? competencyKey : displayName;
    }

    private async Task<DocumentOutcome<AnswerCoachEvaluationView>> EvaluateAsync(
        EvaluationTarget target,
        string? rawAnswerId,
        string? rawAnswer,
        string? rawQuestion,
        CancellationToken ct)
    {
        if (!Guid.TryParse(rawAnswerId, out var answerId))
        {
            return Invalid<AnswerCoachEvaluationView>("answerId", "Provide an answer id.");
        }

        var userId = db.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var lockKey = $"answer-coach:{userId}:{target.Source}:{target.ProfileKey}:{target.SourceItemId}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            ct);
        db.ChangeTracker.Clear();
        var existing = await db.AnswerCoachEvaluations.FirstOrDefaultAsync(
            row => row.Source == target.Source
                && row.ProfileKey == target.ProfileKey
                && row.SourceItemId == target.SourceItemId,
            ct);
        if (existing is not null && existing.AnswerId == answerId)
        {
            var replay = TryReadFeedback(existing.Evaluation, out var replayFeedback)
                ? new DocumentOutcome<AnswerCoachEvaluationView>.Ok(View(existing, replayFeedback))
                : Failed<AnswerCoachEvaluationView>(EvaluationErrors.AiOutputInvalid);
            await transaction.RollbackAsync(ct);
            return replay;
        }

        var errors = new Dictionary<string, string[]>();
        if (!AnswerCoachRules.TryNormalizeAnswer(rawAnswer, out var answer))
        {
            errors["answer"] = ["Write between 1 and 2000 characters."];
        }

        var question = target.Question;
        if (target.NormalizeQuestion)
        {
            if (AnswerCoachRules.TryNormalizeQuestion(rawQuestion, out var normalizedQuestion))
            {
                question = normalizedQuestion;
            }
            else
            {
                errors["question"] = ["Write between 1 and 2000 characters."];
            }
        }

        if (errors.Count > 0)
        {
            await transaction.RollbackAsync(ct);
            return Invalid<AnswerCoachEvaluationView>(errors);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            await transaction.RollbackAsync(ct);
            return Failed<AnswerCoachEvaluationView>(InterviewErrors.ConsentRequired);
        }

        var rubric = await RubricSnapshot.LoadAsync(db, target.ProfileVersionId, ct);
        if (rubric is null)
        {
            await transaction.RollbackAsync(ct);
            return Failed<AnswerCoachEvaluationView>(EvaluationErrors.AiOutputInvalid);
        }

        var mappedSkillRows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == target.ProfileVersionId
                && profileCompetency.Competency.CompetencyKey == target.CompetencyKey
            orderby skill.SkillKey
            select new { skill.SkillKey, skill.DisplayName }).ToListAsync(ct);
        var mappedSkills = mappedSkillRows
            .Select(row => new MappedSkill(row.SkillKey, row.DisplayName))
            .ToList();
        var competencyRows = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(profileCompetency =>
                profileCompetency.CareerProfileVersionId == target.ProfileVersionId
                && profileCompetency.Competency.CompetencyKey == target.CompetencyKey)
            .Select(profileCompetency => new
            {
                profileCompetency.Competency.Description,
                profileCompetency.LevelExpectations,
            })
            .ToListAsync(ct);
        var competencyGuidance = competencyRows.FirstOrDefault();
        var competencyDescription = competencyGuidance?.Description?.Trim() ?? string.Empty;
        var levelExpectation = ProfileCompetencyGuidance.ExpectationFor(
            ProfileCompetencyGuidance.ParseLevelExpectations(competencyGuidance?.LevelExpectations),
            target.JudgedLevel);

        var evaluationId = existing?.Id ?? Guid.NewGuid();
        var operationId = $"answer-coach:{evaluationId}:eval:{answerId:D}:gen:{Guid.NewGuid().ToString("N")[..8]}";
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var ai = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();
            var result = await ai.GenerateStructuredAsync<EvaluationModel>(
                new StructuredRequest(
                    operationId,
                    TaskAliases.TextReasoning,
                    EvaluationPrompts.SystemInstruction,
                    EvaluationPrompts.UserContent(new EvaluationPromptInput(
                        question,
                        answer,
                        target.CompetencyKey,
                        target.QuestionType,
                        target.TargetLevel,
                        target.JudgedLevel,
                        rubric,
                        mappedSkills,
                        competencyDescription,
                        levelExpectation)),
                    EvaluationPrompts.SchemaJson,
                    InterviewId: null),
                ct);
            var normalized = EvaluationValidation.Normalize(
                result.Value,
                rubric,
                evaluationId,
                target.CompetencyKey,
                target.JudgedLevel);
            if (normalized is null)
            {
                await transaction.RollbackAsync(ct);
                return Failed<AnswerCoachEvaluationView>(EvaluationErrors.AiOutputInvalid);
            }

            var feedback = new AnswerCoachFeedbackView(
                normalized.Dimensions,
                normalized.Strengths,
                normalized.Weaknesses,
                normalized.ImprovedAnswer);
            var now = clock.GetUtcNow();
            var row = existing ?? new AnswerCoachEvaluation { Id = evaluationId, CreatedAt = now };
            row.Source = target.Source;
            row.ProfileKey = target.ProfileKey;
            row.ProfileVersion = target.ProfileVersion;
            row.SourceItemId = target.SourceItemId;
            row.CompetencyKey = target.CompetencyKey;
            row.CompetencyDisplayName = target.CompetencyDisplayName;
            row.Question = question;
            row.TargetLevel = target.TargetLevel;
            row.JudgedLevel = target.JudgedLevel;
            row.Answer = answer;
            row.AnswerId = answerId;
            row.Evaluation = JsonSerializer.Serialize(feedback, JsonOptions);
            row.ModelId = result.ModelId;
            row.PromptVersion = EvaluationPrompts.PromptVersion;
            row.EvaluatedAt = now;
            row.UpdatedAt = now;
            if (existing is null)
            {
                db.AnswerCoachEvaluations.Add(row);
            }

            db.AnswerCoachAttempts.Add(new AnswerCoachAttempt
            {
                Id = Guid.NewGuid(),
                Source = row.Source,
                ProfileKey = row.ProfileKey,
                SourceItemId = row.SourceItemId,
                ProfileVersion = row.ProfileVersion,
                TargetLevel = row.TargetLevel,
                JudgedLevel = row.JudgedLevel,
                Answer = row.Answer,
                Evaluation = row.Evaluation,
                WeightedScore = AnswerCoachScore.Weighted(feedback.Dimensions, rubric.Dimensions),
                ModelId = row.ModelId,
                PromptVersion = row.PromptVersion,
                EvaluatedAt = now,
            });
            await db.SaveChangesAsync(ct);
            // The advisory lock above keeps two checks of one item from trimming at the same time.
            await db.AnswerCoachAttempts
                .Where(attempt => attempt.Source == target.Source
                    && attempt.ProfileKey == target.ProfileKey
                    && attempt.SourceItemId == target.SourceItemId)
                .OrderByDescending(attempt => attempt.EvaluatedAt)
                .ThenByDescending(attempt => attempt.Id)
                .Skip(KeptAttempts)
                .ExecuteDeleteAsync(ct);
            await transaction.CommitAsync(ct);
            return new DocumentOutcome<AnswerCoachEvaluationView>.Ok(View(row, feedback));
        }
        catch (AiException error)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return new DocumentOutcome<AnswerCoachEvaluationView>.AiFailed(error);
        }
    }

    private static bool TryReadFeedback(string? evaluation, out AnswerCoachFeedbackView feedback)
    {
        feedback = null!;
        if (string.IsNullOrWhiteSpace(evaluation))
        {
            return false;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<AnswerCoachFeedbackView>(evaluation, JsonOptions);
            if (parsed is null
                || parsed.Dimensions is null
                || parsed.Strengths is null
                || parsed.Weaknesses is null
                || parsed.ImprovedAnswer is null)
            {
                return false;
            }

            feedback = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private static AnswerCoachEvaluationView View(AnswerCoachEvaluation row, AnswerCoachFeedbackView feedback) =>
        new(
            row.Id,
            row.Source,
            row.ProfileKey,
            row.ProfileVersion,
            row.SourceItemId,
            row.CompetencyKey,
            row.CompetencyDisplayName,
            row.Question,
            row.TargetLevel,
            row.JudgedLevel,
            row.Answer,
            row.AnswerId,
            row.EvaluatedAt,
            row.UpdatedAt,
            feedback);

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private static DocumentOutcome<T> Invalid<T>(Dictionary<string, string[]> errors) =>
        new DocumentOutcome<T>.Invalid(errors);

    private sealed record EvaluationTarget(
        string Source,
        string ProfileKey,
        int ProfileVersion,
        Guid ProfileVersionId,
        string SourceItemId,
        string CompetencyKey,
        string CompetencyDisplayName,
        string Question,
        string TargetLevel,
        string JudgedLevel,
        string QuestionType,
        bool NormalizeQuestion);
}
