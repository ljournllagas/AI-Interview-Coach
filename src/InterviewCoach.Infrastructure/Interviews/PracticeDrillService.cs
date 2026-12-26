using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBriefs;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed class PracticeDrillService(
    AppDbContext db,
    IServiceScopeFactory scopes,
    SettingsService settings,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<PracticeDrillView>> CreateAsync(
        Guid interviewId,
        Guid turnId,
        CancellationToken ct)
    {
        var interview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<PracticeDrillView>(InterviewErrors.NotFound);
        }

        var turn = await db.InterviewTurns
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == turnId && row.InterviewId == interviewId, ct);
        if (turn is null)
        {
            return Failed<PracticeDrillView>(EvaluationErrors.TurnNotFound);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<PracticeDrillView>(InterviewErrors.ConsentRequired);
        }

        var evaluation = await db.AnswerEvaluations
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.TurnId == turnId, ct);
        if (interview.Status != InterviewStatuses.Ended
            || string.IsNullOrWhiteSpace(turn.Answer)
            || evaluation is null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.SourceNotEligible);
        }

        var now = clock.GetUtcNow();
        var drill = new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceInterviewId = interview.Id,
            SourceTurnId = turn.Id,
            CareerProfileId = interview.CareerProfileId,
            CareerProfileVersionId = interview.CareerProfileVersionId,
            Question = turn.Question,
            CompetencyKey = turn.CompetencyKey,
            QuestionType = turn.QuestionType,
            TargetLevel = interview.TargetLevel,
            JudgedLevel = evaluation.JudgedLevel,
            Status = PracticeDrillStatuses.Ready,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PracticeDrills.Add(drill);
        await db.SaveChangesAsync(ct);

        return Ok(await ViewAsync(drill, ct));
    }

    public async Task<DocumentOutcome<PracticeDrillView>> CreateFromPrepBriefAsync(
        Guid briefId,
        PrepBriefDrillInput input,
        CancellationToken ct)
    {
        if (input.QuestionIndex is null or < 0)
        {
            return Invalid<PracticeDrillView>("questionIndex", "Choose a likely question to practise.");
        }

        var brief = await db.PrepBriefs
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == briefId, ct);
        if (brief is null)
        {
            return Failed<PracticeDrillView>(PrepBriefErrors.NotFound);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<PracticeDrillView>(InterviewErrors.ConsentRequired);
        }

        if (!PrepBriefContentReader.TryReadQuestion(
                brief.Content,
                input.QuestionIndex.Value,
                out var question,
                out var kind))
        {
            return Invalid<PracticeDrillView>("questionIndex", "Choose a likely question from this prep brief.");
        }

        Guid? versionId = null;
        var profile = await db.CareerProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == brief.CareerProfileId, ct);
        if (profile is not null)
        {
            if (profile.CurrentVersionNumber is { } currentNumber)
            {
                versionId = await db.CareerProfileVersions
                    .AsNoTracking()
                    .Where(row => row.CareerProfileId == profile.Id
                        && row.Status == "published"
                        && row.VersionNumber == currentNumber)
                    .Select(row => (Guid?)row.Id)
                    .FirstOrDefaultAsync(ct);
            }

            versionId ??= await db.CareerProfileVersions
                .AsNoTracking()
                .Where(row => row.CareerProfileId == profile.Id)
                .OrderByDescending(row => row.VersionNumber)
                .ThenByDescending(row => row.PublishedAt)
                .Select(row => (Guid?)row.Id)
                .FirstOrDefaultAsync(ct);
        }

        if (versionId is null)
        {
            return Failed<PracticeDrillView>(ProgressErrors.CareerProfileNotFound);
        }

        var now = clock.GetUtcNow();
        var drill = new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceInterviewId = null,
            SourceTurnId = null,
            SourcePrepBriefId = brief.Id,
            SourceQuestionIndex = input.QuestionIndex.Value,
            CareerProfileId = brief.CareerProfileId,
            CareerProfileVersionId = versionId.Value,
            Question = question,
            CompetencyKey = "prep-brief",
            QuestionType = kind,
            TargetLevel = "ai_assessed",
            JudgedLevel = "mid",
            Status = PracticeDrillStatuses.Ready,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PracticeDrills.Add(drill);
        await db.SaveChangesAsync(ct);

        return Ok(await ViewAsync(drill, ct));
    }

    // Copies the question only: the learner's own answer and note never reach a drill or a prompt.
    public async Task<DocumentOutcome<PracticeDrillView>> CreateFromRealQuestionAsync(
        Guid jobInterviewId,
        Guid questionId,
        CancellationToken ct)
    {
        // The row lock of the record: two clicks give one drill, and no record save or interview delete removes
        // the question midway.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await JobInterviewService.LockRowAsync(db, jobInterviewId, ct);
        var source = await (
            from question in db.JobInterviewQuestions.AsNoTracking()
            join interview in db.JobInterviews.AsNoTracking() on question.JobInterviewId equals interview.Id
            where question.Id == questionId && question.JobInterviewId == jobInterviewId
            select new
            {
                question.Question,
                question.QuestionType,
                question.CompetencyKey,
                interview.CareerProfileKey,
                interview.TargetLevel,
            }).FirstOrDefaultAsync(ct);
        if (source is null)
        {
            return Failed<PracticeDrillView>((404, "JOB_INTERVIEW_QUESTION_NOT_FOUND", "This question is no longer in the record. Reload the page."));
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<PracticeDrillView>(InterviewErrors.ConsentRequired);
        }

        var competencyKey = source.CompetencyKey ?? "prep-brief";
        var questionType = source.QuestionType switch
        {
            JobInterviewQuestionTypes.Behavioral => BehavioralThemes.QuestionType,
            JobInterviewQuestionTypes.Design => "scenarioDesign",
            _ => "concept",
        };

        var newest = await db.PracticeDrills
            .AsNoTracking()
            .Where(row => row.SourceJobInterviewQuestionId == questionId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(ct);
        if (newest is not null
            && newest.Status != PracticeDrillStatuses.Evaluated
            && newest.Question == source.Question
            && newest.QuestionType == questionType
            && newest.CompetencyKey == competencyKey)
        {
            return Ok(await ViewAsync(newest, ct));
        }

        var version = await db.CareerProfileVersions
            .AsNoTracking()
            .Where(row => row.CareerProfile.ProfileKey == source.CareerProfileKey
                && row.CareerProfile.CurrentVersionNumber == row.VersionNumber
                && row.Status == "published")
            .Select(row => new { row.Id, row.CareerProfileId })
            .FirstOrDefaultAsync(ct);
        if (version is null)
        {
            return Failed<PracticeDrillView>(ProgressErrors.CareerProfileNotFound);
        }

        var now = clock.GetUtcNow();
        var drill = new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceJobInterviewQuestionId = questionId,
            CareerProfileId = version.CareerProfileId,
            CareerProfileVersionId = version.Id,
            Question = source.Question,
            CompetencyKey = competencyKey,
            QuestionType = questionType,
            TargetLevel = source.TargetLevel,
            JudgedLevel = source.TargetLevel,
            Status = PracticeDrillStatuses.Ready,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PracticeDrills.Add(drill);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok(await ViewAsync(drill, ct));
    }

    public async Task<DocumentOutcome<PracticeDrillView>> ReadAsync(
        Guid id,
        CancellationToken ct)
    {
        var drill = await db.PracticeDrills
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        if (drill is null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
        }

        return Ok(await ViewAsync(drill, ct));
    }

    public async Task<DocumentOutcome<PracticeDrillView>> AnswerAsync(
        Guid id,
        AnswerInput input,
        CancellationToken ct)
    {
        if (!Guid.TryParse(input.AnswerId, out var answerId))
        {
            return Invalid<PracticeDrillView>("answerId", "Provide an answer id.");
        }

        var drill = await db.PracticeDrills
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        if (drill is null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
        }

        if (drill.AnswerId == answerId)
        {
            return Ok(await ViewAsync(drill, ct));
        }

        if (drill.AnswerId is not null || drill.Answer is not null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.AlreadyAnswered);
        }

        var text = input.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 20_000)
        {
            return Invalid<PracticeDrillView>("text", "Write between 1 and 20,000 characters.");
        }

        var now = clock.GetUtcNow();
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE practice_drills
            SET answer = {text}, answer_id = {answerId}, answered_at = {now},
                updated_at = {now}, status = 'answered'
            WHERE id = {id} AND user_id = {db.RequireUserId()} AND status = 'ready' AND answer IS NULL AND answer_id IS NULL
            """,
            ct);
        if (affected == 0)
        {
            var current = await db.PracticeDrills
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == id, ct);
            if (current is null)
            {
                return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
            }

            return current.AnswerId == answerId
                ? Ok(await ViewAsync(current, ct))
                : Failed<PracticeDrillView>(PracticeDrillErrors.AlreadyAnswered);
        }

        return await EvaluateLockedAsync(id, ct);
    }

    public Task<DocumentOutcome<PracticeDrillView>> EvaluateAsync(
        Guid id,
        CancellationToken ct) =>
        EvaluateLockedAsync(id, ct);

    public static string OperationId(Guid drillId, Guid answerId) =>
        $"practice-drill:{drillId}:eval:{answerId}:gen:{Guid.NewGuid().ToString("N")[..8]}";

    private async Task<DocumentOutcome<PracticeDrillView>> EvaluateLockedAsync(
        Guid id,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.ChangeTracker.Clear();
        var drill = await db.PracticeDrills
            .FromSqlInterpolated($"SELECT * FROM practice_drills WHERE id = {id} AND user_id = {db.RequireUserId()} FOR UPDATE")
            .FirstOrDefaultAsync(ct);
        if (drill is null)
        {
            await transaction.RollbackAsync(ct);
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
        }

        if (drill.Status == PracticeDrillStatuses.Evaluated)
        {
            var current = await ViewAsync(drill, ct);
            await transaction.RollbackAsync(ct);
            return Ok(current);
        }

        if (drill.Status != PracticeDrillStatuses.Answered
            || drill.Answer is null
            || drill.AnswerId is null)
        {
            await transaction.RollbackAsync(ct);
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotAnswered);
        }

        var rubric = await RubricSnapshot.LoadAsync(db, drill.CareerProfileVersionId, ct);
        if (rubric is null)
        {
            await transaction.RollbackAsync(ct);
            return Failed<PracticeDrillView>(EvaluationErrors.AiOutputInvalid);
        }

        var mappedSkillRows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == drill.CareerProfileVersionId
                && profileCompetency.Competency.CompetencyKey == drill.CompetencyKey
            orderby skill.SkillKey
            select new { skill.SkillKey, skill.DisplayName }).ToListAsync(ct);
        var mappedSkills = mappedSkillRows
            .Select(row => new MappedSkill(row.SkillKey, row.DisplayName))
            .ToList();
        var competencyRows = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(profileCompetency =>
                profileCompetency.CareerProfileVersionId == drill.CareerProfileVersionId
                && profileCompetency.Competency.CompetencyKey == drill.CompetencyKey)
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
            drill.JudgedLevel);
        if (competencyGuidance is null
            && (drill.SourcePrepBriefId is not null || drill.CompetencyKey == "prep-brief"))
        {
            var options = await db.ProfileCompetencies
                .AsNoTracking()
                .Where(row => row.CareerProfileVersionId == drill.CareerProfileVersionId)
                .OrderBy(row => row.SortOrder)
                .Select(row => new PrepBriefCompetencyOption(
                    row.Competency.CompetencyKey,
                    row.Competency.DisplayName,
                    row.Competency.Description,
                    row.LevelExpectations,
                    row.SortOrder))
                .ToListAsync(ct);
            var matched = PrepBriefCompetencyMatcher.Match(drill.Question, options);
            if (matched is not null)
            {
                competencyDescription = matched.Description.Trim();
                levelExpectation = ProfileCompetencyGuidance.ExpectationFor(
                    ProfileCompetencyGuidance.ParseLevelExpectations(matched.LevelExpectations),
                    drill.JudgedLevel);
            }
            else
            {
                competencyDescription = string.Empty;
                levelExpectation = string.Empty;
            }
        }

        // A drill repeats a follow-up only when its source Turn was one; a prep-brief question has no source Turn.
        var source = drill.SourceTurnId is { } sourceId
            ? await db.InterviewTurns.AsNoTracking().FirstOrDefaultAsync(turn => turn.Id == sourceId, ct)
            : null;
        var isFollowUp = source is { IsFollowUp: true };
        var design = source is { DesignStage: not null }
            ? DesignContexts.For(
                await db.Interviews.AsNoTracking().FirstAsync(row => row.Id == source.InterviewId, ct), source)
            : null;
        var askStar = BehavioralThemes.AsksStar(drill.QuestionType, isFollowUp, drill.CompetencyKey);

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var ai = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();
            var result = await ai.GenerateStructuredAsync<EvaluationModel>(
                new StructuredRequest(
                    OperationId(drill.Id, drill.AnswerId.Value),
                    TaskAliases.TextReasoning,
                    EvaluationPrompts.SystemInstruction,
                    EvaluationPrompts.UserContent(new EvaluationPromptInput(
                        drill.Question,
                        drill.Answer,
                        drill.CompetencyKey,
                        drill.QuestionType,
                        drill.TargetLevel,
                        drill.JudgedLevel,
                        rubric,
                        mappedSkills,
                        competencyDescription,
                        levelExpectation,
                        AskStar: askStar,
                        Design: design,
                        BoardText: DesignBoardText.Of(source?.AnswerBoard),
                        BoardIsOriginal: true)),
                    EvaluationPrompts.SchemaJson,
                    InterviewId: null),
                ct);
            var normalized = EvaluationValidation.Normalize(
                result.Value,
                rubric,
                drill.Id,
                drill.CompetencyKey,
                drill.JudgedLevel,
                askStar);
            if (normalized is null)
            {
                await transaction.RollbackAsync(ct);
                return Failed<PracticeDrillView>(EvaluationErrors.AiOutputInvalid);
            }

            var now = clock.GetUtcNow();
            drill.Evaluation = JsonSerializer.Serialize(
                new PracticeDrillEvaluationView(
                    normalized.Dimensions,
                    normalized.Strengths,
                    normalized.Weaknesses,
                    normalized.ImprovedAnswer,
                    normalized.Star),
                JsonOptions);
            drill.ModelId = result.ModelId;
            drill.PromptVersion = EvaluationPrompts.PromptVersion;
            drill.EvaluatedAt = now;
            drill.UpdatedAt = now;
            drill.Status = PracticeDrillStatuses.Evaluated;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(await ViewAsync(drill, ct));
        }
        catch (AiException error)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return new DocumentOutcome<PracticeDrillView>.AiFailed(error);
        }
    }

    private async Task<PracticeDrillView> ViewAsync(PracticeDrill drill, CancellationToken ct)
    {
        var sourceKind = drill.SourceJobInterviewQuestionId is not null ? RealQuestionDrills.SourceKind
            : drill.SourcePrepBriefId is null ? "interview" : "prep_brief";
        Interview? sourceInterview = null;
        if (sourceKind == "interview" && drill.SourceInterviewId is { } sourceInterviewId)
        {
            sourceInterview = await db.Interviews
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == sourceInterviewId, ct);
        }

        Guid? sourceJobDescriptionId = null;
        string competencyDisplayName;
        string sourceInterviewTitle;
        if (sourceKind == "prep_brief")
        {
            var briefJob = await (
                from brief in db.PrepBriefs.AsNoTracking()
                join version in db.JobDescriptionVersions.AsNoTracking()
                    on brief.JobDescriptionVersionId equals version.Id
                join job in db.JobDescriptions.AsNoTracking()
                    on version.JobDescriptionId equals job.Id
                where brief.Id == drill.SourcePrepBriefId!.Value
                select new { job.Id, job.Title }).FirstOrDefaultAsync(ct);
            sourceJobDescriptionId = briefJob?.Id;
            sourceInterviewTitle = string.IsNullOrWhiteSpace(briefJob?.Title)
                ? "Untitled job description"
                : briefJob.Title.Trim();
            competencyDisplayName = "Prep brief question";
        }
        else
        {
            var real = sourceKind == RealQuestionDrills.SourceKind;
            sourceInterviewTitle = real ? RealQuestionDrills.Title
                : string.IsNullOrWhiteSpace(sourceInterview?.TargetRoleTitle) ? "Interview"
                : sourceInterview.TargetRoleTitle;
            competencyDisplayName = (real ? RealQuestionDrills.KeyName(drill.CompetencyKey) : null)
                ?? await (
                    from profileCompetency in db.ProfileCompetencies.AsNoTracking()
                    join competency in db.CareerCompetencies.AsNoTracking()
                        on profileCompetency.CompetencyId equals competency.Id
                    where profileCompetency.CareerProfileVersionId == drill.CareerProfileVersionId
                        && competency.CompetencyKey == drill.CompetencyKey
                    select competency.DisplayName).FirstOrDefaultAsync(ct)
                ?? BehavioralThemes.DisplayName(drill.CompetencyKey) ?? drill.CompetencyKey;
        }

        Guid? sourceJobInterviewId = drill.SourceJobInterviewQuestionId is { } sourceQuestionId
            ? await db.JobInterviewQuestions.AsNoTracking()
                .Where(row => row.Id == sourceQuestionId)
                .Select(row => (Guid?)row.JobInterviewId)
                .FirstOrDefaultAsync(ct)
            : null;

        var careerProfileKey = sourceInterview?.CareerProfileKey
            ?? await db.CareerProfiles
                .AsNoTracking()
                .Where(row => row.Id == drill.CareerProfileId)
                .Select(row => row.ProfileKey)
                .FirstOrDefaultAsync(ct)
            ?? string.Empty;
        var profileVersion = await db.CareerProfileVersions
            .AsNoTracking()
            .Where(row => row.Id == drill.CareerProfileVersionId)
            .Select(row => new { row.DisplayName, row.VersionNumber })
            .FirstOrDefaultAsync(ct);
        var careerProfileDisplayName = profileVersion?.DisplayName ?? string.Empty;
        var profileVersionNumber = profileVersion?.VersionNumber ?? 0;

        PracticeDrillEvaluationView? evaluation = drill.Status != PracticeDrillStatuses.Evaluated
            || drill.Evaluation is null
            ? null
            : JsonSerializer.Deserialize<PracticeDrillEvaluationView>(drill.Evaluation, JsonOptions);
        // The learner's first answer and its stored feedback are shown in every status, so the
        // ready drill can be answered with the weaknesses in view. The first evaluation's
        // stronger answer stays withheld until the drill is evaluated, so it can't be copied.
        PracticeDrillOriginalView? original = null;
        DesignDrillView? design = null;
        DesignBoard? originalBoard = null;
        if (sourceKind == "interview" && drill.SourceTurnId is { } sourceTurnId)
        {
            var sourceTurn = await db.InterviewTurns
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == sourceTurnId, ct);
            design = sourceInterview is not null && sourceTurn is not null
                && DesignContexts.For(sourceInterview, sourceTurn) is { } context
                    ? new DesignDrillView(context.Title, context.Goal)
                    : null;
            originalBoard = DesignBoardRules.Read(sourceTurn?.AnswerBoard);
            var sourceEvaluation = await db.AnswerEvaluations
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.TurnId == sourceTurnId, ct);
            if (sourceTurn is not null && sourceEvaluation is not null)
            {
                original = BuildOriginal(
                    sourceTurn.Answer,
                    sourceEvaluation.Scores,
                    includeImprovedAnswer: drill.Status == PracticeDrillStatuses.Evaluated);
            }
        }

        return new PracticeDrillView(
            drill.Id,
            drill.Status,
            drill.SourceInterviewId,
            drill.SourceTurnId,
            sourceInterviewTitle,
            careerProfileKey,
            careerProfileDisplayName,
            profileVersionNumber,
            drill.CompetencyKey,
            competencyDisplayName,
            drill.Question,
            drill.QuestionType,
            drill.TargetLevel,
            drill.JudgedLevel,
            drill.Answer,
            drill.AnswerId,
            drill.AnsweredAt,
            drill.EvaluatedAt,
            evaluation,
            original,
            drill.CreatedAt,
            drill.UpdatedAt,
            sourceKind,
            drill.SourcePrepBriefId,
            drill.SourceQuestionIndex,
            sourceJobDescriptionId,
            sourceJobInterviewId,
            drill.SourceJobInterviewQuestionId,
            design,
            originalBoard);
    }

    internal static PracticeDrillOriginalView? BuildOriginal(
        string? answer,
        string? storedScores,
        bool includeImprovedAnswer)
    {
        if (string.IsNullOrWhiteSpace(storedScores))
        {
            return null;
        }

        var stored = JsonSerializer.Deserialize<StoredEvaluationScores>(storedScores, JsonOptions);
        if (stored is null)
        {
            return null;
        }

        return new PracticeDrillOriginalView(
            answer ?? string.Empty,
            new PracticeDrillEvaluationView(
                stored.Dimensions ?? [],
                stored.Strengths ?? [],
                stored.Weaknesses ?? [],
                includeImprovedAnswer ? stored.ImprovedAnswer ?? string.Empty : string.Empty,
                stored.Star));
    }

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private sealed record StoredEvaluationScores(
        IReadOnlyList<EvaluationDimension>? Dimensions,
        string[]? Strengths,
        string[]? Weaknesses,
        string? ImprovedAnswer,
        StarView? Star = null);
}
