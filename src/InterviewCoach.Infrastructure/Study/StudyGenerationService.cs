using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Progress;
using InterviewCoach.Application.Study;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Study;

public sealed class StudyGenerationService(
    AppDbContext db,
    IGenerativeAIProvider ai,
    SettingsService settings,
    ProgressService progress,
    StudyService study,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<StudyLessonView>> GenerateLessonAsync(
        Guid workspaceId,
        StudyLessonGenerationOptionsInput? input,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string? style = null;
        if (!string.IsNullOrWhiteSpace(input?.Style))
        {
            var normalizedStyle = input.Style.Trim().ToLowerInvariant();
            if (StudyLessonStyleOptions.IsValid(normalizedStyle))
            {
                style = normalizedStyle;
            }
            else
            {
                errors["style"] = ["Choose a lesson style."];
            }
        }

        string? focus = null;
        if (!string.IsNullOrWhiteSpace(input?.Focus))
        {
            var trimmedFocus = input.Focus.Trim();
            if (trimmedFocus.Length > StudyLessonStyleOptions.MaxFocusCharacters)
            {
                errors["focus"] = ["Keep the focus to 200 characters or fewer."];
            }
            else
            {
                focus = trimmedFocus;
            }
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<StudyLessonView>.Invalid(errors);
        }

        var loaded = await LoadAsync(workspaceId, forLesson: true, ct);
        if (loaded.Failure is { } failure)
        {
            return Failed<StudyLessonView>(failure);
        }

        var context = loaded.Context!;
        var userContent = StudyPrompts.LessonUserContent(
            context.PromptInput,
            new StudyLessonOptions(style, focus));
        var inputHash = Hash(userContent);
        StructuredResult<StudyLessonModel> result;
        try
        {
            result = await ai.GenerateStructuredAsync<StudyLessonModel>(
                new StructuredRequest(
                    StudyPrompts.LessonOperationId(workspaceId),
                    TaskAliases.TextReasoning,
                    StudyPrompts.LessonSystemInstruction,
                    userContent,
                    StudyPrompts.LessonSchemaJson,
                    InterviewId: null),
                ct);
        }
        catch (AiException error)
        {
            return new DocumentOutcome<StudyLessonView>.AiFailed(error);
        }

        var normalized = StudyValidation.NormalizeLesson(
            result.Value,
            context.AllowedSourceMap,
            context.ResourceIds);
        if (normalized is null)
        {
            return Failed<StudyLessonView>(StudyErrors.AiOutputInvalid);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.StudyWorkspaces
            .FromSqlInterpolated($"SELECT * FROM study_workspaces WHERE id = {workspaceId} AND user_id = {db.RequireUserId()} FOR UPDATE")
            .Select(row => row.Id)
            .ToListAsync(ct);
        var latestNumber = await db.StudyLessons
            .Where(row => row.StudyWorkspaceId == workspaceId)
            .MaxAsync(row => (int?)row.LessonNumber, ct) ?? 0;
        var lesson = new StudyLesson
        {
            Id = Guid.NewGuid(),
            StudyWorkspaceId = workspaceId,
            LessonNumber = latestNumber + 1,
            Title = normalized.Title,
            MissionTie = normalized.MissionTie,
            OneWin = normalized.OneWin,
            BodyMarkdown = normalized.BodyMarkdown,
            PrimaryResourceId = normalized.PrimaryResourceId,
            Citations = JsonSerializer.Serialize(normalized.Citations, JsonOptions),
            FollowUpReminder = normalized.FollowUpReminder,
            Quiz = JsonSerializer.Serialize(normalized.Quiz, JsonOptions),
            ExplainBack = JsonSerializer.Serialize(normalized.ExplainBack, JsonOptions),
            PromptVersion = StudyPrompts.LessonPromptVersion,
            ModelId = result.ModelId,
            InputHash = inputHash,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.StudyLessons.Add(lesson);
        await db.SaveChangesAsync(ct);
        await study.TouchWorkspaceAsync(workspaceId, now, ct);
        await transaction.CommitAsync(ct);
        return await study.ReadLessonAsync(lesson.Id, ct);
    }

    public async Task<DocumentOutcome<StudyReferenceDocView>> GenerateReferenceAsync(
        Guid workspaceId,
        CancellationToken ct)
    {
        var loaded = await LoadAsync(workspaceId, forLesson: false, ct);
        if (loaded.Failure is { } failure)
        {
            return Failed<StudyReferenceDocView>(failure);
        }

        var context = loaded.Context!;
        var userContent = StudyPrompts.ReferenceUserContent(context.PromptInput);
        var inputHash = Hash(userContent);
        StructuredResult<StudyReferenceModel> result;
        try
        {
            result = await ai.GenerateStructuredAsync<StudyReferenceModel>(
                new StructuredRequest(
                    StudyPrompts.ReferenceOperationId(workspaceId),
                    TaskAliases.TextReasoning,
                    StudyPrompts.ReferenceSystemInstruction,
                    userContent,
                    StudyPrompts.ReferenceSchemaJson,
                    InterviewId: null),
                ct);
        }
        catch (AiException error)
        {
            return new DocumentOutcome<StudyReferenceDocView>.AiFailed(error);
        }

        var normalized = StudyValidation.NormalizeReference(result.Value, context.AllowedSourceMap);
        if (normalized is null)
        {
            return Failed<StudyReferenceDocView>(StudyErrors.AiOutputInvalid);
        }

        var now = clock.GetUtcNow();
        var doc = new StudyReferenceDoc
        {
            Id = Guid.NewGuid(),
            StudyWorkspaceId = workspaceId,
            Title = normalized.Title,
            BodyMarkdown = normalized.BodyMarkdown,
            Citations = JsonSerializer.Serialize(normalized.Citations, JsonOptions),
            PromptVersion = StudyPrompts.ReferencePromptVersion,
            ModelId = result.ModelId,
            InputHash = inputHash,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.StudyReferenceDocs.Add(doc);
        await db.SaveChangesAsync(ct);
        await study.TouchWorkspaceAsync(workspaceId, now, ct);
        return await study.ReadReferenceDocAsync(doc.Id, ct);
    }

    private async Task<(PromptContext? Context, (int Status, string Code, string Detail)? Failure)> LoadAsync(
        Guid workspaceId,
        bool forLesson,
        CancellationToken ct)
    {
        var workspace = await db.StudyWorkspaces
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == workspaceId, ct);
        if (workspace is null)
        {
            return (null, StudyErrors.WorkspaceNotFound);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return (null, InterviewErrors.ConsentRequired);
        }

        var resources = await db.StudyResources
            .AsNoTracking()
            .Where(row => row.StudyWorkspaceId == workspaceId)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(ct);
        if (resources.Count == 0)
        {
            return (null, forLesson
                ? StudyErrors.ResourcesRequired
                : StudyErrors.ReferenceResourcesRequired);
        }

        var records = await db.StudyLearningRecords
            .AsNoTracking()
            .Where(row => row.StudyWorkspaceId == workspaceId)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(ct);
        var lessons = await db.StudyLessons
            .AsNoTracking()
            .Where(row => row.StudyWorkspaceId == workspaceId)
            .OrderBy(row => row.LessonNumber)
            .ToListAsync(ct);
        var lessonIds = lessons.Select(lesson => lesson.Id).ToList();
        var attempts = lessonIds.Count == 0
            ? []
            : await db.StudyQuizAttempts
                .AsNoTracking()
                .Where(row => lessonIds.Contains(row.StudyLessonId))
                .OrderByDescending(row => row.CreatedAt)
                .ThenByDescending(row => row.Id)
                .ToListAsync(ct);
        var attemptsByLesson = attempts
            .GroupBy(row => row.StudyLessonId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var lessonNumberById = lessons.ToDictionary(lesson => lesson.Id, lesson => lesson.LessonNumber);

        var promptResources = resources.Take(StudyPrompts.MaxResources).ToList();
        var allowedSources = new List<StudyCitation>();
        var allowedSourceMap = new Dictionary<string, StudyCitation>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in promptResources)
        {
            var source = new StudyCitation(
                "resource",
                resource.Id.ToString("D"),
                resource.Title);
            allowedSources.Add(source);
            allowedSourceMap[source.SourceId] = source;
        }

        void AddEvidenceSource(string id, string label)
        {
            var source = new StudyCitation("app_evidence", id, label);
            allowedSources.Add(source);
            allowedSourceMap[id] = source;
        }

        if (records.Count > 0)
        {
            AddEvidenceSource("app-evidence:learning-records", "Learning records");
        }

        if (lessons.Count > 0)
        {
            AddEvidenceSource("app-evidence:prior-lessons", "Prior lessons");
        }

        if (attempts.Count > 0)
        {
            AddEvidenceSource("app-evidence:quiz-outcomes", "Quiz outcomes");
        }

        var profileEvidence = await BuildProfileEvidenceAsync(workspace, ct);
        if (!string.IsNullOrWhiteSpace(profileEvidence.DisplayName)
            || !string.IsNullOrWhiteSpace(profileEvidence.CompetencyDisplayName)
            || !string.IsNullOrWhiteSpace(profileEvidence.MasteryText))
        {
            AddEvidenceSource("app-evidence:profile-mastery", "Career Profile and mastery evidence");
        }

        var priorLessons = lessons
            .TakeLast(StudyPrompts.MaxPriorLessons)
            .Select(lesson =>
            {
                var lessonAttempts = attemptsByLesson.GetValueOrDefault(lesson.Id) ?? [];
                var latest = lessonAttempts.FirstOrDefault();
                return new StudyPromptLessonOutcome(
                    lesson.LessonNumber,
                    lesson.Title,
                    lesson.MissionTie,
                    lesson.OneWin,
                    lesson.CompletedAt is not null,
                    lessonAttempts.Count,
                    latest?.CorrectCount,
                    latest?.TotalCount);
            })
            .ToList();
        var quizOutcomes = attempts
            .Where(attempt => lessonNumberById.ContainsKey(attempt.StudyLessonId))
            .Take(StudyPrompts.MaxQuizOutcomes)
            .Select(attempt => new StudyPromptQuizOutcome(
                lessonNumberById[attempt.StudyLessonId],
                attempt.CorrectCount,
                attempt.TotalCount,
                attempt.CreatedAt))
            .ToList();

        var promptInput = new StudyPromptInput(
            workspace.Topic,
            workspace.MissionMarkdown,
            workspace.NotesMarkdown,
            resources
                .Take(StudyPrompts.MaxResources)
                .Select(resource => new StudyPromptResource(
                    resource.Id,
                    resource.Kind,
                    resource.Title,
                    resource.Url,
                    resource.Notes))
                .ToList(),
            records
                .Take(StudyPrompts.MaxLearningRecords)
                .Select(record => new StudyPromptLearningRecord(record.Title, record.BodyMarkdown))
                .ToList(),
            priorLessons,
            quizOutcomes,
            allowedSources,
            profileEvidence.DisplayName,
            workspace.CompetencyKey,
            profileEvidence.CompetencyDisplayName,
            profileEvidence.MasteryText);

        return (new PromptContext(
            promptInput,
            allowedSourceMap,
            promptResources.Select(resource => resource.Id).ToHashSet()), null);
    }

    private async Task<(string? DisplayName, string? CompetencyDisplayName, string? MasteryText)>
        BuildProfileEvidenceAsync(StudyWorkspace workspace, CancellationToken ct)
    {
        if (workspace.CareerProfileId is not { } profileId)
        {
            return (null, null, null);
        }

        var profile = await db.CareerProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == profileId, ct);
        if (profile is null)
        {
            return (null, null, null);
        }

        var current = await ProgressProfileContext.LoadAsync(db, profile.ProfileKey, ct);
        if (current is null)
        {
            return (null, null, null);
        }

        var displayName = current.DisplayName;
        string? competencyDisplayName = null;
        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(workspace.CompetencyKey))
        {
            var competency = await db.ProfileCompetencies
                .AsNoTracking()
                .Include(row => row.Competency)
                .Include(row => row.Skills)
                .ThenInclude(row => row.Skill)
                .FirstOrDefaultAsync(
                    row => row.CareerProfileVersionId == current.VersionId
                        && row.Competency.CompetencyKey == workspace.CompetencyKey,
                    ct);
            if (competency is not null)
            {
                competencyDisplayName = competency.Competency.DisplayName;
                lines.Add($"Competency: {competency.Competency.DisplayName} ({competency.Competency.Category})");
                lines.Add($"Coverage weight: {competency.CoverageWeight.ToString("0.###", CultureInfo.InvariantCulture)}");
                var description = (competency.Competency.Description ?? string.Empty).Trim();
                if (description.Length > 0)
                {
                    lines.Add($"Description: {StudyPrompts.Truncate(description, 400)}");
                }

                var skillsOutcome = await progress.GetSkillsAsync(profile.ProfileKey, ct);
                var skills = skillsOutcome is DocumentOutcome<SkillsProgressView>.Ok ok
                    ? ok.Value.Skills
                    : [];
                var proficiencyBySkill = skills.ToDictionary(
                    skill => skill.SkillKey,
                    StringComparer.OrdinalIgnoreCase);
                foreach (var link in competency.Skills.OrderByDescending(row => row.RelevanceWeight).Take(6))
                {
                    proficiencyBySkill.TryGetValue(link.Skill.SkillKey, out var skillProgress);
                    var proficiency = skillProgress?.Proficiency ?? "not assessed";
                    var evidenceCount = skillProgress?.EvidenceCount ?? 0;
                    lines.Add(
                        $"- {link.Skill.DisplayName}: {proficiency} (evidence {evidenceCount})");
                }
            }
        }

        var masteryText = lines.Count == 0 ? null : string.Join("\n", lines);
        return (displayName, competencyDisplayName, masteryText);
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private sealed record PromptContext(
        StudyPromptInput PromptInput,
        Dictionary<string, StudyCitation> AllowedSourceMap,
        HashSet<Guid> ResourceIds);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);
}
