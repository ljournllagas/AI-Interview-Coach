using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Progress;
using InterviewCoach.Application.Study;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Study;

public sealed class StudyService(AppDbContext db, TimeProvider clock)
{
    public const int MaxTopicCharacters = 200;
    public const int MaxMarkdownCharacters = 20000;
    public const int MaxResourceTitleCharacters = 200;
    public const int MaxResourceUrlCharacters = 2000;
    public const int MaxResourceNotesCharacters = 20000;
    public const int MaxRecordTitleCharacters = 200;
    public const int MaxRecordBodyCharacters = 20000;
    public const int MaxCompetencyKeyCharacters = 120;

    private const int MaxExplainBackKeyPoints = 5;
    private const int MaxExplainBackCitations = 8;
    private const int MaxExplainBackExplanationCharacters = 2000;
    private const int MaxExplainBackAttemptsPerPrompt = 10;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<IReadOnlyList<StudyWorkspaceSummaryView>>> ListAsync(
        CancellationToken ct)
    {
        var workspaces = await db.StudyWorkspaces
            .AsNoTracking()
            .OrderByDescending(workspace => workspace.UpdatedAt)
            .ThenBy(workspace => workspace.Id)
            .ToListAsync(ct);
        var summaries = new List<StudyWorkspaceSummaryView>(workspaces.Count);
        foreach (var workspace in workspaces)
        {
            summaries.Add(await SummaryAsync(workspace, ct));
        }

        return new DocumentOutcome<IReadOnlyList<StudyWorkspaceSummaryView>>.Ok(summaries);
    }

    public async Task<DocumentOutcome<StudyWorkspaceView>> GetAsync(Guid id, CancellationToken ct)
    {
        var workspace = await db.StudyWorkspaces
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        return workspace is null
            ? Failed<StudyWorkspaceView>(StudyErrors.WorkspaceNotFound)
            : Ok(await BuildWorkspaceViewAsync(workspace, ct));
    }

    public async Task<DocumentOutcome<StudyWorkspaceView>> CreateAsync(
        StudyWorkspaceInput? input,
        CancellationToken ct)
    {
        if (input is null)
        {
            return Invalid<StudyWorkspaceView>("topic", "Enter a topic.");
        }

        var errors = new Dictionary<string, string[]>();
        var topic = (input.Topic ?? string.Empty).Trim();
        if (topic.Length > MaxTopicCharacters)
        {
            errors["topic"] = [$"Keep this to {MaxTopicCharacters:N0} characters or fewer."];
        }

        var mission = ValidateMarkdown(input.MissionMarkdown, "missionMarkdown", MaxMarkdownCharacters, errors);
        var notes = ValidateMarkdown(input.NotesMarkdown, "notesMarkdown", MaxMarkdownCharacters, errors);
        var profileKey = input.CareerProfileKey?.Trim();
        var competencyKey = input.CompetencyKey?.Trim();
        if (!string.IsNullOrEmpty(competencyKey))
        {
            if (competencyKey.Length > MaxCompetencyKeyCharacters)
            {
                errors["competencyKey"] = ["Keep the competency key to 120 characters or fewer."];
            }

            if (string.IsNullOrEmpty(profileKey))
            {
                errors["competencyKey"] = ["Choose a Career Profile before linking a competency."];
            }
        }

        if (topic.Length == 0 && string.IsNullOrEmpty(competencyKey))
        {
            errors["topic"] = ["Enter a topic."];
        }

        if (errors.Count > 0)
        {
            return Invalid<StudyWorkspaceView>(errors);
        }

        ProgressProfileContext? profile = null;
        string? competencyDisplayName = null;
        if (!string.IsNullOrEmpty(profileKey))
        {
            profile = await ProgressProfileContext.LoadAsync(db, profileKey, ct);
            if (profile is null)
            {
                return Failed<StudyWorkspaceView>(ProgressErrors.CareerProfileNotFound);
            }

            if (!string.IsNullOrEmpty(competencyKey))
            {
                competencyDisplayName = await db.ProfileCompetencies
                    .AsNoTracking()
                    .Where(row => row.CareerProfileVersionId == profile.VersionId
                        && row.Competency.CompetencyKey == competencyKey)
                    .Select(row => row.Competency.DisplayName)
                    .FirstOrDefaultAsync(ct);
                if (competencyDisplayName is null)
                {
                    return Invalid<StudyWorkspaceView>(
                        "competencyKey",
                        "Choose a competency from the selected Career Profile.");
                }
            }
        }

        if (topic.Length == 0)
        {
            topic = competencyDisplayName!;
        }

        var now = clock.GetUtcNow();
        var workspace = new StudyWorkspace
        {
            Id = Guid.NewGuid(),
            Topic = topic,
            MissionMarkdown = mission,
            NotesMarkdown = notes,
            CareerProfileId = profile?.ProfileId,
            CompetencyKey = string.IsNullOrEmpty(competencyKey) ? null : competencyKey,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.StudyWorkspaces.Add(workspace);
        if (profile is not null && !string.IsNullOrEmpty(competencyKey))
        {
            foreach (var seed in StudyResourceCatalog.ForCompetency(profile.ProfileKey, competencyKey))
            {
                db.StudyResources.Add(new StudyResource
                {
                    Id = Guid.NewGuid(),
                    StudyWorkspaceId = workspace.Id,
                    Kind = seed.Kind,
                    Title = seed.Title,
                    Url = seed.Url,
                    Notes = seed.Notes,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
        }

        await db.SaveChangesAsync(ct);

        return Ok(await BuildWorkspaceViewAsync(workspace, ct));
    }

    public async Task<DocumentOutcome<StudyWorkspaceView>> UpdateAsync(
        Guid id,
        StudyWorkspaceUpdateInput? input,
        CancellationToken ct)
    {
        var workspace = await db.StudyWorkspaces.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (workspace is null)
        {
            return Failed<StudyWorkspaceView>(StudyErrors.WorkspaceNotFound);
        }

        if (input is null)
        {
            return Invalid<StudyWorkspaceView>("topic", "Enter a topic.");
        }

        var errors = new Dictionary<string, string[]>();
        var topic = ValidateRequired(input.Topic, "topic", "Enter a topic.", MaxTopicCharacters, errors);
        var mission = ValidateMarkdown(input.MissionMarkdown, "missionMarkdown", MaxMarkdownCharacters, errors);
        var notes = ValidateMarkdown(input.NotesMarkdown, "notesMarkdown", MaxMarkdownCharacters, errors);
        if (errors.Count > 0)
        {
            return Invalid<StudyWorkspaceView>(errors);
        }

        workspace.Topic = topic;
        workspace.MissionMarkdown = mission;
        workspace.NotesMarkdown = notes;
        workspace.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Ok(await BuildWorkspaceViewAsync(workspace, ct));
    }

    public async Task<DocumentOutcome<bool>> DeleteAsync(Guid id, CancellationToken ct)
    {
        var workspace = await db.StudyWorkspaces.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (workspace is null)
        {
            return Failed<bool>(StudyErrors.WorkspaceNotFound);
        }

        db.StudyWorkspaces.Remove(workspace);
        await db.SaveChangesAsync(ct);
        return Ok(true);
    }

    public async Task<DocumentOutcome<StudyResourceView>> AddResourceAsync(
        Guid workspaceId,
        StudyResourceInput? input,
        CancellationToken ct)
    {
        var workspace = await db.StudyWorkspaces.FirstOrDefaultAsync(row => row.Id == workspaceId, ct);
        if (workspace is null)
        {
            return Failed<StudyResourceView>(StudyErrors.WorkspaceNotFound);
        }

        var normalized = ValidateResource(input, out var errors);
        if (normalized is null)
        {
            return Invalid<StudyResourceView>(errors);
        }

        var now = clock.GetUtcNow();
        var resource = new StudyResource
        {
            Id = Guid.NewGuid(),
            StudyWorkspaceId = workspace.Id,
            Kind = normalized.Value.Kind,
            Title = normalized.Value.Title,
            Url = normalized.Value.Url,
            Notes = normalized.Value.Notes,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.StudyResources.Add(resource);
        workspace.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return Ok(ToResourceView(resource));
    }

    public async Task<DocumentOutcome<StudyResourceView>> UpdateResourceAsync(
        Guid workspaceId,
        Guid resourceId,
        StudyResourceInput? input,
        CancellationToken ct)
    {
        var workspaceExists = await db.StudyWorkspaces
            .AsNoTracking()
            .AnyAsync(row => row.Id == workspaceId, ct);
        if (!workspaceExists)
        {
            return Failed<StudyResourceView>(StudyErrors.WorkspaceNotFound);
        }

        var resource = await db.StudyResources
            .FirstOrDefaultAsync(row => row.Id == resourceId && row.StudyWorkspaceId == workspaceId, ct);
        if (resource is null)
        {
            return Failed<StudyResourceView>(StudyErrors.ResourceNotFound);
        }

        var normalized = ValidateResource(input, out var errors);
        if (normalized is null)
        {
            return Invalid<StudyResourceView>(errors);
        }

        var now = clock.GetUtcNow();
        resource.Kind = normalized.Value.Kind;
        resource.Title = normalized.Value.Title;
        resource.Url = normalized.Value.Url;
        resource.Notes = normalized.Value.Notes;
        resource.UpdatedAt = now;
        await TouchWorkspaceAsync(workspaceId, now, ct);
        await db.SaveChangesAsync(ct);
        return Ok(ToResourceView(resource));
    }

    public async Task<DocumentOutcome<bool>> DeleteResourceAsync(
        Guid workspaceId,
        Guid resourceId,
        CancellationToken ct)
    {
        var workspaceExists = await db.StudyWorkspaces
            .AsNoTracking()
            .AnyAsync(row => row.Id == workspaceId, ct);
        if (!workspaceExists)
        {
            return Failed<bool>(StudyErrors.WorkspaceNotFound);
        }

        var resource = await db.StudyResources
            .FirstOrDefaultAsync(row => row.Id == resourceId && row.StudyWorkspaceId == workspaceId, ct);
        if (resource is null)
        {
            return Failed<bool>(StudyErrors.ResourceNotFound);
        }

        db.StudyResources.Remove(resource);
        await TouchWorkspaceAsync(workspaceId, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return Ok(true);
    }

    public async Task<DocumentOutcome<StudyLearningRecordView>> AddLearningRecordAsync(
        Guid workspaceId,
        StudyLearningRecordInput? input,
        CancellationToken ct)
    {
        var workspaceExists = await db.StudyWorkspaces
            .AsNoTracking()
            .AnyAsync(row => row.Id == workspaceId, ct);
        if (!workspaceExists)
        {
            return Failed<StudyLearningRecordView>(StudyErrors.WorkspaceNotFound);
        }

        var normalized = ValidateRecord(input, out var errors);
        if (normalized is null)
        {
            return Invalid<StudyLearningRecordView>(errors);
        }

        var now = clock.GetUtcNow();
        var record = new StudyLearningRecord
        {
            Id = Guid.NewGuid(),
            StudyWorkspaceId = workspaceId,
            Title = normalized.Value.Title,
            BodyMarkdown = normalized.Value.Body,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.StudyLearningRecords.Add(record);
        await TouchWorkspaceAsync(workspaceId, now, ct);
        await db.SaveChangesAsync(ct);
        return Ok(ToRecordView(record));
    }

    public async Task<DocumentOutcome<StudyLearningRecordView>> UpdateLearningRecordAsync(
        Guid workspaceId,
        Guid recordId,
        StudyLearningRecordInput? input,
        CancellationToken ct)
    {
        var workspaceExists = await db.StudyWorkspaces
            .AsNoTracking()
            .AnyAsync(row => row.Id == workspaceId, ct);
        if (!workspaceExists)
        {
            return Failed<StudyLearningRecordView>(StudyErrors.WorkspaceNotFound);
        }

        var record = await db.StudyLearningRecords
            .FirstOrDefaultAsync(row => row.Id == recordId && row.StudyWorkspaceId == workspaceId, ct);
        if (record is null)
        {
            return Failed<StudyLearningRecordView>(StudyErrors.LearningRecordNotFound);
        }

        var normalized = ValidateRecord(input, out var errors);
        if (normalized is null)
        {
            return Invalid<StudyLearningRecordView>(errors);
        }

        var now = clock.GetUtcNow();
        record.Title = normalized.Value.Title;
        record.BodyMarkdown = normalized.Value.Body;
        record.UpdatedAt = now;
        await TouchWorkspaceAsync(workspaceId, now, ct);
        await db.SaveChangesAsync(ct);
        return Ok(ToRecordView(record));
    }

    public async Task<DocumentOutcome<bool>> DeleteLearningRecordAsync(
        Guid workspaceId,
        Guid recordId,
        CancellationToken ct)
    {
        var workspaceExists = await db.StudyWorkspaces
            .AsNoTracking()
            .AnyAsync(row => row.Id == workspaceId, ct);
        if (!workspaceExists)
        {
            return Failed<bool>(StudyErrors.WorkspaceNotFound);
        }

        var record = await db.StudyLearningRecords
            .FirstOrDefaultAsync(row => row.Id == recordId && row.StudyWorkspaceId == workspaceId, ct);
        if (record is null)
        {
            return Failed<bool>(StudyErrors.LearningRecordNotFound);
        }

        db.StudyLearningRecords.Remove(record);
        await TouchWorkspaceAsync(workspaceId, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return Ok(true);
    }

    public async Task<DocumentOutcome<StudyLessonView>> ReadLessonAsync(
        Guid lessonId,
        CancellationToken ct)
    {
        var lesson = await db.StudyLessons
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == lessonId, ct);
        if (lesson is null)
        {
            return Failed<StudyLessonView>(StudyErrors.LessonNotFound);
        }

        return Ok(await BuildLessonViewAsync(lesson, ct));
    }

    public async Task<DocumentOutcome<StudyLessonView>> CompleteLessonAsync(
        Guid lessonId,
        CancellationToken ct)
    {
        var lesson = await db.StudyLessons.FirstOrDefaultAsync(row => row.Id == lessonId, ct);
        if (lesson is null)
        {
            return Failed<StudyLessonView>(StudyErrors.LessonNotFound);
        }

        if (lesson.CompletedAt is null)
        {
            var now = clock.GetUtcNow();
            lesson.CompletedAt = now;
            lesson.UpdatedAt = now;
            await TouchWorkspaceAsync(lesson.StudyWorkspaceId, now, ct);
            await db.SaveChangesAsync(ct);
        }

        return Ok(await BuildLessonViewAsync(lesson, ct));
    }

    public async Task<DocumentOutcome<StudyQuizAttemptView>> SubmitQuizAttemptAsync(
        Guid lessonId,
        StudyQuizAttemptInput? input,
        CancellationToken ct)
    {
        var lesson = await db.StudyLessons
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == lessonId, ct);
        if (lesson is null)
        {
            return Failed<StudyQuizAttemptView>(StudyErrors.LessonNotFound);
        }

        var quiz = ReadQuiz(lesson.Quiz);
        if (quiz.Count == 0)
        {
            return Invalid<StudyQuizAttemptView>("answers", "This lesson has no quiz to attempt.");
        }

        var answers = input?.Answers;
        if (answers is null || answers.Count != quiz.Count)
        {
            return Invalid<StudyQuizAttemptView>("answers", "Answer every quiz question once.");
        }

        var byQuestion = new Dictionary<string, StudyQuizAnswerInput>(StringComparer.Ordinal);
        foreach (var answer in answers)
        {
            var questionId = answer?.QuestionId?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(questionId)
                || !byQuestion.TryAdd(questionId, answer!)
                || answer!.SelectedOptionIndex is null)
            {
                return Invalid<StudyQuizAttemptView>("answers", "Answer every quiz question once.");
            }
        }

        var results = new List<StudyQuizAnswerResultView>(quiz.Count);
        var correctCount = 0;
        foreach (var question in quiz)
        {
            if (!byQuestion.TryGetValue(question.Id, out var answer))
            {
                return Invalid<StudyQuizAttemptView>("answers", "Answer every quiz question once.");
            }

            var selected = answer.SelectedOptionIndex!.Value;
            if (selected < 0 || selected >= question.Options.Count)
            {
                return Invalid<StudyQuizAttemptView>("answers", "Choose one listed option for every quiz question.");
            }

            var correct = selected == question.CorrectOptionIndex;
            if (correct)
            {
                correctCount++;
            }

            var rationales = OptionRationales(question, selected, correct);
            results.Add(new StudyQuizAnswerResultView(
                question.Id,
                selected,
                question.CorrectOptionIndex,
                correct,
                question.Explanation,
                rationales.Selected,
                rationales.Correct));
        }

        var now = clock.GetUtcNow();
        var attempt = new StudyQuizAttempt
        {
            Id = Guid.NewGuid(),
            StudyLessonId = lesson.Id,
            Answers = JsonSerializer.Serialize(results, JsonOptions),
            CorrectCount = correctCount,
            TotalCount = quiz.Count,
            CreatedAt = now,
        };
        db.StudyQuizAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);

        return Ok(ToAttemptView(attempt, results));
    }

    public async Task<DocumentOutcome<StudyQuizAnswerResultView>> CheckQuizAnswerAsync(
        Guid lessonId,
        StudyQuizAnswerInput? input,
        CancellationToken ct)
    {
        var lesson = await db.StudyLessons
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == lessonId, ct);
        if (lesson is null)
        {
            return Failed<StudyQuizAnswerResultView>(StudyErrors.LessonNotFound);
        }

        var quiz = ReadQuiz(lesson.Quiz);
        if (quiz.Count == 0)
        {
            return Invalid<StudyQuizAnswerResultView>("questionId", "This lesson has no quiz to attempt.");
        }

        var questionId = input?.QuestionId?.Trim();
        var question = quiz.FirstOrDefault(row => string.Equals(row.Id, questionId, StringComparison.Ordinal));
        if (string.IsNullOrEmpty(questionId) || question is null)
        {
            return Invalid<StudyQuizAnswerResultView>("questionId", "Choose a quiz question.");
        }

        var selected = input?.SelectedOptionIndex;
        if (selected is null || selected < 0 || selected >= question.Options.Count)
        {
            return Invalid<StudyQuizAnswerResultView>(
                "selectedOptionIndex",
                "Choose one listed option for this quiz question.");
        }

        var correct = selected.Value == question.CorrectOptionIndex;
        var rationales = OptionRationales(question, selected.Value, correct);
        return Ok(new StudyQuizAnswerResultView(
            question.Id,
            selected.Value,
            question.CorrectOptionIndex,
            correct,
            question.Explanation ?? "",
            rationales.Selected,
            rationales.Correct));
    }

    public async Task<DocumentOutcome<IReadOnlyList<StudyQuizAttemptView>>> ListQuizAttemptsAsync(
        Guid lessonId,
        CancellationToken ct)
    {
        var lessonExists = await db.StudyLessons
            .AsNoTracking()
            .AnyAsync(row => row.Id == lessonId, ct);
        if (!lessonExists)
        {
            return Failed<IReadOnlyList<StudyQuizAttemptView>>(StudyErrors.LessonNotFound);
        }

        var attempts = await db.StudyQuizAttempts
            .AsNoTracking()
            .Where(attempt => attempt.StudyLessonId == lessonId)
            .OrderByDescending(attempt => attempt.CreatedAt)
            .ThenByDescending(attempt => attempt.Id)
            .ToListAsync(ct);
        var views = attempts
            .Select(attempt => ToAttemptView(attempt, ReadAttemptResults(attempt)))
            .ToList();
        return Ok<IReadOnlyList<StudyQuizAttemptView>>(views);
    }

    public async Task<DocumentOutcome<StudyQuizAttemptView>> ReadQuizAttemptAsync(
        Guid attemptId,
        CancellationToken ct)
    {
        var attempt = await db.StudyQuizAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == attemptId, ct);
        if (attempt is null)
        {
            return Failed<StudyQuizAttemptView>(StudyErrors.QuizAttemptNotFound);
        }

        return Ok(ToAttemptView(attempt, ReadAttemptResults(attempt)));
    }

    public async Task<DocumentOutcome<StudyExplainBackAttemptView>> SaveExplainBackAttemptAsync(
        Guid lessonId,
        StudyExplainBackAttemptInput? input,
        CancellationToken ct)
    {
        var lesson = await db.StudyLessons
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == lessonId, ct);
        if (lesson is null)
        {
            return Failed<StudyExplainBackAttemptView>(StudyErrors.LessonNotFound);
        }

        var trimmedPromptId = input?.PromptId?.Trim() ?? string.Empty;
        var prompt = string.IsNullOrEmpty(trimmedPromptId)
            ? null
            : ReadExplainBack(lesson.ExplainBack)
                .FirstOrDefault(row => string.Equals(row.Id, trimmedPromptId, StringComparison.Ordinal));
        var promptValid = prompt is not null
            && ReviewQueueRules.IsCanonicalExplainBackPromptId(prompt.Id)
            && prompt.KeyPoints.Count is >= 2 and <= MaxExplainBackKeyPoints;

        var errors = new Dictionary<string, string[]>();
        if (!promptValid)
        {
            errors["promptId"] = ["Choose an Explain it back prompt."];
        }

        var explanation = (input?.Explanation ?? string.Empty).Trim();
        if (explanation.Length == 0)
        {
            errors["explanation"] = ["Write your explanation first."];
        }
        else if (explanation.Length > MaxExplainBackExplanationCharacters)
        {
            errors["explanation"] = ["Keep your explanation to 2,000 characters or fewer."];
        }

        var indexes = input?.CheckedKeyPointIndexes ?? [];
        if (promptValid
            && (indexes.Any(index => index < 0 || index >= prompt!.KeyPoints.Count)
                || indexes.Distinct().Count() != indexes.Count))
        {
            errors["checkedKeyPointIndexes"] = ["Choose key points from the list."];
        }

        if (errors.Count > 0)
        {
            return Invalid<StudyExplainBackAttemptView>(errors);
        }

        var promptId = prompt!.Id;
        var sortedIndexes = indexes.Order().ToList();
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var attempt = new StudyExplainBackAttempt
        {
            Id = Guid.NewGuid(),
            StudyLessonId = lessonId,
            PromptId = promptId,
            Explanation = explanation,
            CheckedKeyPoints = JsonSerializer.Serialize(sortedIndexes, JsonOptions),
            CheckedCount = sortedIndexes.Count,
            KeyPointCount = prompt.KeyPoints.Count,
            CreatedAt = now,
        };
        db.StudyExplainBackAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        var keepIds = db.StudyExplainBackAttempts
            .Where(row => row.StudyLessonId == lessonId && row.PromptId == promptId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(MaxExplainBackAttemptsPerPrompt)
            .Select(row => row.Id);
        await db.StudyExplainBackAttempts
            .Where(row => row.StudyLessonId == lessonId
                && row.PromptId == promptId
                && !keepIds.Contains(row.Id))
            .ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok(ToExplainBackAttemptView(attempt, sortedIndexes));
    }

    public async Task<DocumentOutcome<IReadOnlyList<StudyExplainBackAttemptView>>> ListExplainBackAttemptsAsync(
        Guid lessonId,
        CancellationToken ct)
    {
        var lessonExists = await db.StudyLessons
            .AsNoTracking()
            .AnyAsync(row => row.Id == lessonId, ct);
        if (!lessonExists)
        {
            return Failed<IReadOnlyList<StudyExplainBackAttemptView>>(StudyErrors.LessonNotFound);
        }

        var attempts = await db.StudyExplainBackAttempts
            .AsNoTracking()
            .Where(row => row.StudyLessonId == lessonId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(ct);
        var views = new List<StudyExplainBackAttemptView>(attempts.Count);
        var perPromptCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var attempt in attempts)
        {
            var count = perPromptCounts.GetValueOrDefault(attempt.PromptId);
            if (count >= MaxExplainBackAttemptsPerPrompt)
            {
                continue;
            }

            perPromptCounts[attempt.PromptId] = count + 1;
            views.Add(ToExplainBackAttemptView(attempt, ReadCheckedKeyPoints(attempt.CheckedKeyPoints)));
        }

        return Ok<IReadOnlyList<StudyExplainBackAttemptView>>(views);
    }

    public async Task<DocumentOutcome<StudyReferenceDocView>> ReadReferenceDocAsync(
        Guid referenceId,
        CancellationToken ct)
    {
        var doc = await db.StudyReferenceDocs
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == referenceId, ct);
        return doc is null
            ? Failed<StudyReferenceDocView>(StudyErrors.ReferenceDocNotFound)
            : Ok(ToReferenceDocView(doc));
    }

    internal async Task<StudyWorkspaceView> BuildWorkspaceViewAsync(
        StudyWorkspace workspace,
        CancellationToken ct)
    {
        var link = await ResolveLinkAsync(db, workspace.CareerProfileId, workspace.CompetencyKey, ct);
        var linkedCompetencyKey = link.Key is null || string.IsNullOrEmpty(workspace.CompetencyKey)
            ? null
            : workspace.CompetencyKey;
        var resources = await db.StudyResources
            .AsNoTracking()
            .Where(row => row.StudyWorkspaceId == workspace.Id)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(ct);
        var resourceTitles = resources.ToDictionary(resource => resource.Id, resource => resource.Title);
        var lessons = await db.StudyLessons
            .AsNoTracking()
            .Where(row => row.StudyWorkspaceId == workspace.Id)
            .OrderBy(row => row.LessonNumber)
            .ToListAsync(ct);
        var lessonIds = lessons.Select(lesson => lesson.Id).ToList();
        var attempts = lessonIds.Count == 0
            ? []
            : await db.StudyQuizAttempts
                .AsNoTracking()
                .Where(attempt => lessonIds.Contains(attempt.StudyLessonId))
                .OrderByDescending(attempt => attempt.CreatedAt)
                .ThenByDescending(attempt => attempt.Id)
                .ToListAsync(ct);
        var attemptsByLesson = attempts
            .GroupBy(attempt => attempt.StudyLessonId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var references = await db.StudyReferenceDocs
            .AsNoTracking()
            .Where(row => row.StudyWorkspaceId == workspace.Id)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(ct);
        var records = await db.StudyLearningRecords
            .AsNoTracking()
            .Where(row => row.StudyWorkspaceId == workspace.Id)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(ct);

        return new StudyWorkspaceView(
            workspace.Id,
            workspace.Topic,
            workspace.MissionMarkdown,
            workspace.NotesMarkdown,
            link.Key,
            link.DisplayName,
            linkedCompetencyKey,
            link.CompetencyDisplayName,
            resources.Select(ToResourceView).ToList(),
            lessons.Select(lesson => BuildLessonView(
                    lesson,
                    resourceTitles.GetValueOrDefault(lesson.PrimaryResourceId ?? Guid.Empty),
                    attemptsByLesson.GetValueOrDefault(lesson.Id) ?? []))
                .ToList(),
            references.Select(ToReferenceDocView).ToList(),
            records.Select(ToRecordView).ToList(),
            workspace.CreatedAt,
            workspace.UpdatedAt);
    }

    private async Task<StudyWorkspaceSummaryView> SummaryAsync(
        StudyWorkspace workspace,
        CancellationToken ct)
    {
        var link = await ResolveLinkAsync(db, workspace.CareerProfileId, workspace.CompetencyKey, ct);
        return new StudyWorkspaceSummaryView(
            workspace.Id,
            workspace.Topic,
            link.Key,
            link.DisplayName,
            link.Key is null || string.IsNullOrEmpty(workspace.CompetencyKey)
                ? null
                : workspace.CompetencyKey,
            await db.StudyResources.CountAsync(row => row.StudyWorkspaceId == workspace.Id, ct),
            await db.StudyLessons.CountAsync(row => row.StudyWorkspaceId == workspace.Id, ct),
            await db.StudyReferenceDocs.CountAsync(row => row.StudyWorkspaceId == workspace.Id, ct),
            await db.StudyLearningRecords.CountAsync(row => row.StudyWorkspaceId == workspace.Id, ct),
            workspace.CreatedAt,
            workspace.UpdatedAt);
    }

    internal static async Task<(string? Key, string? DisplayName, string? CompetencyDisplayName)> ResolveLinkAsync(
        AppDbContext db,
        Guid? careerProfileId,
        string? competencyKey,
        CancellationToken ct)
    {
        if (careerProfileId is null)
        {
            return (null, null, null);
        }

        var profile = await db.CareerProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == careerProfileId.Value, ct);
        if (profile is null)
        {
            return (null, null, null);
        }

        var current = await ProgressProfileContext.LoadAsync(db, profile.ProfileKey, ct);
        if (current is null)
        {
            return (null, null, null);
        }

        string? competencyDisplayName = null;
        if (!string.IsNullOrEmpty(competencyKey))
        {
            competencyDisplayName = await db.ProfileCompetencies
                .AsNoTracking()
                .Where(row => row.CareerProfileVersionId == current.VersionId
                    && row.Competency.CompetencyKey == competencyKey)
                .Select(row => row.Competency.DisplayName)
                .FirstOrDefaultAsync(ct);
        }

        return (profile.ProfileKey, current.DisplayName, competencyDisplayName);
    }

    private async Task<StudyLessonView> BuildLessonViewAsync(StudyLesson lesson, CancellationToken ct)
    {
        string? primaryTitle = null;
        if (lesson.PrimaryResourceId is { } resourceId)
        {
            primaryTitle = await db.StudyResources
                .AsNoTracking()
                .Where(row => row.Id == resourceId)
                .Select(row => row.Title)
                .FirstOrDefaultAsync(ct);
        }

        var attempts = await db.StudyQuizAttempts
            .AsNoTracking()
            .Where(row => row.StudyLessonId == lesson.Id)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(ct);
        return BuildLessonView(lesson, primaryTitle, attempts);
    }

    private static StudyLessonView BuildLessonView(
        StudyLesson lesson,
        string? primaryResourceTitle,
        IReadOnlyList<StudyQuizAttempt> attempts)
    {
        var quiz = ReadQuiz(lesson.Quiz)
            .Select(question => new StudyQuizQuestionView(question.Id, question.Prompt, question.Options))
            .ToList();
        var explainBack = ReadExplainBack(lesson.ExplainBack);
        var latest = attempts.Count == 0 ? null : ToAttemptSummary(attempts[0]);
        return new StudyLessonView(
            lesson.Id,
            lesson.StudyWorkspaceId,
            lesson.LessonNumber,
            lesson.Title,
            lesson.MissionTie,
            lesson.OneWin,
            lesson.BodyMarkdown,
            lesson.PrimaryResourceId,
            primaryResourceTitle,
            ReadCitations(lesson.Citations),
            lesson.FollowUpReminder,
            quiz,
            explainBack,
            lesson.CompletedAt,
            attempts.Count,
            latest,
            lesson.PromptVersion,
            lesson.ModelId,
            lesson.CreatedAt,
            lesson.UpdatedAt);
    }

    internal async Task TouchWorkspaceAsync(Guid workspaceId, DateTimeOffset now, CancellationToken ct)
    {
        await db.StudyWorkspaces
            .Where(row => row.Id == workspaceId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UpdatedAt, now), ct);
    }

    private static (string Kind, string Title, string? Url, string Notes)? ValidateResource(
        StudyResourceInput? input,
        out Dictionary<string, string[]> errors)
    {
        errors = [];
        if (input is null)
        {
            errors["title"] = ["Enter a resource title."];
            return null;
        }

        var kind = (input.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (!StudyResourceKinds.IsValid(kind))
        {
            errors["kind"] = ["Choose a resource type."];
        }

        var title = ValidateRequired(input.Title, "title", "Enter a resource title.", MaxResourceTitleCharacters, errors);
        var url = string.IsNullOrWhiteSpace(input.Url) ? null : input.Url.Trim();
        if (url is not null)
        {
            if (url.Length > MaxResourceUrlCharacters)
            {
                errors["url"] = ["Keep the URL to 2,000 characters or fewer."];
            }
            else if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed)
                || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
            {
                errors["url"] = ["Enter an http or https URL."];
            }
        }

        var notes = ValidateMarkdown(input.Notes, "notes", MaxResourceNotesCharacters, errors);
        return errors.Count > 0 ? null : (kind, title, url, notes);
    }

    private static (string Title, string Body)? ValidateRecord(
        StudyLearningRecordInput? input,
        out Dictionary<string, string[]> errors)
    {
        errors = [];
        if (input is null)
        {
            errors["title"] = ["Enter a record title."];
            return null;
        }

        var title = ValidateRequired(input.Title, "title", "Enter a record title.", MaxRecordTitleCharacters, errors);
        var body = ValidateRequired(
            input.BodyMarkdown,
            "bodyMarkdown",
            "Write a learning record.",
            MaxRecordBodyCharacters,
            errors);
        return errors.Count > 0 ? null : (title, body);
    }

    private static string ValidateRequired(
        string? value,
        string field,
        string blankMessage,
        int maxLength,
        Dictionary<string, string[]> errors)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            errors[field] = [blankMessage];
        }
        else if (trimmed.Length > maxLength)
        {
            errors[field] = [$"Keep this to {maxLength:N0} characters or fewer."];
        }

        return trimmed;
    }

    private static string ValidateMarkdown(
        string? value,
        string field,
        int maxLength,
        Dictionary<string, string[]> errors)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length > maxLength)
        {
            errors[field] = [$"Keep this to {maxLength:N0} characters or fewer."];
        }

        return trimmed;
    }

    private static StudyResourceView ToResourceView(StudyResource resource) =>
        new(
            resource.Id,
            resource.Kind,
            resource.Title,
            resource.Url,
            resource.Notes,
            resource.CreatedAt,
            resource.UpdatedAt);

    private static StudyLearningRecordView ToRecordView(StudyLearningRecord record) =>
        new(
            record.Id,
            record.StudyWorkspaceId,
            record.Title,
            record.BodyMarkdown,
            record.CreatedAt,
            record.UpdatedAt);

    private static StudyReferenceDocView ToReferenceDocView(StudyReferenceDoc doc) =>
        new(
            doc.Id,
            doc.StudyWorkspaceId,
            doc.Title,
            doc.BodyMarkdown,
            ReadCitations(doc.Citations),
            doc.PromptVersion,
            doc.ModelId,
            doc.CreatedAt,
            doc.UpdatedAt);

    internal static StudyAttemptSummaryView ToAttemptSummary(StudyQuizAttempt attempt)
    {
        var results = ReadAttemptResults(attempt);
        return new(
            attempt.Id,
            attempt.CorrectCount,
            attempt.TotalCount,
            attempt.CreatedAt,
            MissedQuestionIds(results));
    }

    private static StudyQuizAttemptView ToAttemptView(
        StudyQuizAttempt attempt,
        IReadOnlyList<StudyQuizAnswerResultView> results) =>
        new(
            attempt.Id,
            attempt.StudyLessonId,
            attempt.CorrectCount,
            attempt.TotalCount,
            results,
            MissedQuestionIds(results),
            attempt.CreatedAt);

    internal static IReadOnlyList<string> MissedQuestionIds(IReadOnlyList<StudyQuizAnswerResultView> results)
    {
        var missed = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var result in results)
        {
            if (!result.Correct && !string.IsNullOrWhiteSpace(result.QuestionId) && seen.Add(result.QuestionId))
            {
                missed.Add(result.QuestionId);
            }
        }

        return missed;
    }

    internal static IReadOnlyList<StudyCitation> ReadCitations(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<IReadOnlyList<StudyCitation>>(json ?? "[]", JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static IReadOnlyList<StoredStudyQuizQuestion> ReadQuiz(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<IReadOnlyList<StoredStudyQuizQuestion>>(json ?? "[]", JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static IReadOnlyList<StudyExplainBackPromptView> ReadExplainBack(string? json)
    {
        List<StoredStudyExplainBackPrompt?>? raw;
        try
        {
            raw = JsonSerializer.Deserialize<List<StoredStudyExplainBackPrompt?>>(json ?? "[]", JsonOptions);
        }
        catch (JsonException)
        {
            return [];
        }
        catch (NotSupportedException)
        {
            return [];
        }

        if (raw is null)
        {
            return [];
        }

        var prompts = new List<StudyExplainBackPromptView>(raw.Count);
        foreach (var item in raw)
        {
            if (item is null)
            {
                continue;
            }

            var id = item.Id?.Trim();
            var prompt = item.Prompt?.Trim();
            var modelAnswer = item.ModelAnswer?.Trim();
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(prompt) || string.IsNullOrEmpty(modelAnswer))
            {
                continue;
            }

            var keyPoints = new List<string>();
            if (item.KeyPoints is not null)
            {
                foreach (var point in item.KeyPoints)
                {
                    var trimmed = point?.Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        continue;
                    }

                    keyPoints.Add(trimmed);
                    if (keyPoints.Count == MaxExplainBackKeyPoints)
                    {
                        break;
                    }
                }
            }

            var citations = new List<StudyCitation>();
            if (item.Citations is not null)
            {
                foreach (var citation in item.Citations)
                {
                    if (citation is null)
                    {
                        continue;
                    }

                    var kind = citation.Kind?.Trim();
                    var sourceId = citation.SourceId?.Trim();
                    var label = citation.Label?.Trim();
                    if (string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(label))
                    {
                        continue;
                    }

                    citations.Add(new StudyCitation(kind, sourceId, label));
                    if (citations.Count == MaxExplainBackCitations)
                    {
                        break;
                    }
                }
            }

            prompts.Add(new StudyExplainBackPromptView(id, prompt, keyPoints, modelAnswer, citations));
        }

        return prompts;
    }

    private static StudyExplainBackAttemptView ToExplainBackAttemptView(
        StudyExplainBackAttempt attempt,
        IReadOnlyList<int> checkedKeyPointIndexes) =>
        new(
            attempt.Id,
            attempt.PromptId,
            attempt.Explanation,
            checkedKeyPointIndexes,
            attempt.CheckedCount,
            attempt.KeyPointCount,
            attempt.CreatedAt);

    internal static IReadOnlyList<int> ReadCheckedKeyPoints(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<IReadOnlyList<int>>(json ?? "[]", JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
        catch (NotSupportedException)
        {
            return [];
        }
    }

    internal static IReadOnlyList<StudyQuizAnswerResultView> ReadAttemptResults(StudyQuizAttempt attempt) =>
        ReadAttemptResults(attempt.Answers);

    internal static IReadOnlyList<StudyQuizAnswerResultView> ReadAttemptResults(string? answers)
    {
        List<StudyQuizAnswerResultView?>? raw;
        try
        {
            raw = JsonSerializer.Deserialize<List<StudyQuizAnswerResultView?>>(answers ?? "[]", JsonOptions);
        }
        catch (JsonException)
        {
            return [];
        }
        catch (NotSupportedException)
        {
            return [];
        }

        if (raw is null)
        {
            return [];
        }

        var results = new List<StudyQuizAnswerResultView>(raw.Count);
        foreach (var item in raw)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.QuestionId))
            {
                continue;
            }

            results.Add(item with
            {
                QuestionId = item.QuestionId.Trim(),
                Explanation = item.Explanation ?? "",
                SelectedOptionExplanation = Clean(item.SelectedOptionExplanation),
                CorrectOptionExplanation = Clean(item.CorrectOptionExplanation),
            });
        }

        return results;
    }

    private static (string? Selected, string? Correct) OptionRationales(
        StoredStudyQuizQuestion question,
        int selected,
        bool correct)
    {
        if (correct
            || question.OptionExplanations is null
            || question.OptionExplanations.Count != question.Options.Count)
        {
            return (null, null);
        }

        return (
            RationaleAt(question.OptionExplanations, selected),
            RationaleAt(question.OptionExplanations, question.CorrectOptionIndex));
    }

    private static string? RationaleAt(IReadOnlyList<string> rationales, int index) =>
        index < 0 || index >= rationales.Count ? null : Clean(rationales[index]);

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        Invalid<T>(new Dictionary<string, string[]> { [field] = [message] });

    private static DocumentOutcome<T> Invalid<T>(Dictionary<string, string[]> errors) =>
        new DocumentOutcome<T>.Invalid(errors);
}
