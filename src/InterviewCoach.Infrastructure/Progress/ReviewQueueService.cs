using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.PrepBank;
using InterviewCoach.Application.Progress;
using InterviewCoach.Application.Study;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.Infrastructure.Glossary;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Study;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Progress;

public sealed class ReviewQueueService(
    AppDbContext db,
    TimeProvider clock,
    LearningPlanService learningPlans,
    PrepBankQueries prepBanks)
{
    private const string LearningPlanDescription = "Review due — practice this competency again.";

    private const string QuizMissDescription = "Missed in the latest quiz attempt.";

    private const string DrillDescription = "Rated Needs practice.";

    private const string PrepBankDescription = "Rated Needs practice.";

    private const string GlossaryDescription = "Rated Needs practice.";

    private const string RecalledDescriptionSuffix = " Recall it again to keep it fresh.";

    private const string ExplainBackDescription = "Key points missed in your latest explanation.";

    public async Task<DocumentOutcome<ReviewQueueView>> GetAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var completions = await LoadCompletionsAsync(ct);
        var upcoming = new List<DateTimeOffset>();
        var (learningPlanItems, nextReviewAt) = await BuildLearningPlanItemsAsync(now, completions, ct);
        var quizItems = await BuildQuizMissItemsAsync(now, completions, upcoming, ct);
        var drillItems = await BuildDrillItemsAsync(now, completions, upcoming, ct);
        var prepBankItems = await BuildPrepBankItemsAsync(now, completions, upcoming, ct);
        var glossaryItems = await BuildGlossaryItemsAsync(now, completions, upcoming, ct);
        var explainBackItems = await BuildExplainBackItemsAsync(now, completions, upcoming, ct);
        var codingAttemptItems = await BuildCodingAttemptItemsAsync(now, completions, upcoming, ct);
        var practiceDrillItems = await BuildPracticeDrillItemsAsync(now, completions, upcoming, ct);
        foreach (var dueAt in upcoming)
        {
            if (dueAt > now && (nextReviewAt is null || dueAt < nextReviewAt))
            {
                nextReviewAt = dueAt;
            }
        }

        var hasReviewHistory = completions.Count > 0
            || await db.InterviewDrillProgress.AsNoTracking().AnyAsync(ct)
            || await db.PrepBankProgress.AsNoTracking().AnyAsync(row => row.RatedAt != null, ct)
            || await db.GlossaryTermProgresses.AsNoTracking().AnyAsync(row => row.RatedAt != null, ct);
        var items = ReviewQueueRules.SelectSession(
            learningPlanItems,
            quizItems,
            drillItems,
            prepBankItems,
            glossaryItems,
            explainBackItems,
            codingAttemptItems,
            practiceDrillItems);
        var counts = new ReviewSourceCounts(
            learningPlanItems.Count,
            quizItems.Count,
            drillItems.Count,
            prepBankItems.Count,
            glossaryItems.Count,
            explainBackItems.Count,
            codingAttemptItems.Count,
            practiceDrillItems.Count,
            learningPlanItems.Count
                + quizItems.Count
                + drillItems.Count
                + prepBankItems.Count
                + glossaryItems.Count
                + explainBackItems.Count
                + codingAttemptItems.Count
                + practiceDrillItems.Count);
        return new DocumentOutcome<ReviewQueueView>.Ok(
            new ReviewQueueView(
                ReviewQueueRules.ManilaToday(now),
                counts.Total,
                items,
                counts,
                nextReviewAt,
                hasReviewHistory));
    }

    public async Task<DocumentOutcome<ReviewCompletionView>> CompleteAsync(
        ReviewCompletionInput? input,
        CancellationToken ct)
    {
        var trimmedSource = input?.Source?.Trim();
        var trimmedKey = input?.ItemKey?.Trim();
        var source = ReviewQueueRules.CanonicalizeSource(trimmedSource);
        var errors = new Dictionary<string, string[]>();
        if (source is null)
        {
            errors["source"] = ["Choose a review item source."];
        }

        if (string.IsNullOrEmpty(trimmedKey) || trimmedKey.Length > 200)
        {
            errors["itemKey"] = ["Choose a review item."];
        }
        else
        {
            var keyValid = source is null
                ? ReviewQueueRules.IsValidItemKeySyntax(trimmedKey)
                : ReviewQueueRules.TryCanonicalizeItemKey(source, trimmedKey, out _);
            if (!keyValid)
            {
                errors["itemKey"] = ["Choose a review item."];
            }
        }

        var outcome = ReviewQueueRules.CanonicalizeOutcome(input?.Outcome);
        var rating = input?.Rating?.Trim();
        if (input?.Outcome is not null && outcome is null)
        {
            errors["outcome"] = ["Choose skip, recalled or missed."];
        }
        else if (source is not null && outcome is not null)
        {
            var allowed = outcome == ReviewQueueRules.OutcomeSkip
                ? ReviewQueueRules.IsSkippableSource(source)
                : ReviewQueueRules.IsOutcomeSource(source);
            if (!allowed)
            {
                errors["outcome"] = ["This review item can't take that outcome."];
            }
        }

        if (input?.Rating is not null && source is not null)
        {
            if (!ReviewQueueRules.IsRatedSource(source) || !ReviewQueueRules.IsValidRating(source, rating))
            {
                errors["rating"] = ["Choose a rating for this review item."];
            }
            else if (outcome is not null)
            {
                errors["rating"] = ["Send a rating or an outcome, not both."];
            }
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<ReviewCompletionView>.Invalid(errors);
        }

        ReviewQueueRules.TryCanonicalizeItemKey(source!, trimmedKey!, out var canonicalKey);
        var now = clock.GetUtcNow();
        if (ReviewQueueRules.IsRatedSource(source!) && (input?.Rating is not null || outcome is not null))
        {
            return await CompleteRatedAsync(source!, canonicalKey, input?.Rating is null ? null : rating, now, ct);
        }

        return source switch
        {
            ReviewQueueRules.SourceLearningPlan => await CompleteLearningPlanAsync(canonicalKey, now, ct),
            ReviewQueueRules.SourceQuizMiss => await CompleteQuizMissAsync(canonicalKey, outcome, now, ct),
            ReviewQueueRules.SourceDrill => await CompleteDrillAsync(canonicalKey, now, ct),
            ReviewQueueRules.SourceGlossary => await CompleteGlossaryAsync(canonicalKey, now, ct),
            ReviewQueueRules.SourceExplainBack => await CompleteExplainBackAsync(canonicalKey, outcome, now, ct),
            ReviewQueueRules.SourceCodingAttempt => await CompleteCodingAttemptAsync(canonicalKey, outcome, now, ct),
            ReviewQueueRules.SourcePracticeDrill => await CompletePracticeDrillAsync(canonicalKey, outcome, now, ct),
            _ => await CompletePrepBankAsync(canonicalKey, now, ct),
        };
    }

    private async Task<Dictionary<(string Source, string ItemKey), ReviewCompletion>> LoadCompletionsAsync(
        CancellationToken ct)
    {
        var completions = new Dictionary<(string Source, string ItemKey), ReviewCompletion>();
        foreach (var completion in await db.ReviewCompletions.AsNoTracking().ToListAsync(ct))
        {
            completions[(completion.Source, completion.ItemKey)] = completion;
        }

        return completions;
    }

    private async Task<(IReadOnlyList<ReviewItemView> Items, DateTimeOffset? NextReviewAt)> BuildLearningPlanItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        CancellationToken ct)
    {
        var planRows = await db.LearningPlanItems
            .AsNoTracking()
            .Where(item => item.Status == "active")
            .ToListAsync(ct);
        var candidates = new List<LearningPlanCandidate>();
        DateTimeOffset? nextReviewAt = null;
        if (planRows.Count == 0)
        {
            return ([], null);
        }

        var profileIds = planRows.Select(item => item.CareerProfileId).Distinct().ToList();
        var profileRows = await db.CareerProfiles
            .AsNoTracking()
            .Where(profile => profileIds.Contains(profile.Id))
            .Select(profile => new { profile.Id, profile.ProfileKey })
            .ToListAsync(ct);
        var profileKeyById = profileRows.ToDictionary(row => row.Id, row => row.ProfileKey);
        foreach (var group in planRows.GroupBy(item => item.CareerProfileId))
        {
            if (!profileKeyById.TryGetValue(group.Key, out var profileKey))
            {
                continue;
            }

            var context = await ProgressProfileContext.LoadAsync(db, profileKey, ct);
            if (context is null)
            {
                continue;
            }

            var competencies = await learningPlans.LoadCompetenciesAsync(context, ct);
            var metadata = competencies.ToDictionary(row => row.CompetencyKey, StringComparer.Ordinal);
            var evidenceByCompetency = await learningPlans.LoadEvidenceAsync(context, metadata, competencies, ct);
            foreach (var item in group)
            {
                if (!metadata.TryGetValue(item.CompetencyKey, out var competency))
                {
                    continue;
                }

                var evidence = evidenceByCompetency.GetValueOrDefault(item.CompetencyKey) ?? [];
                var key = ReviewQueueRules.LearningPlanKey(item.Id);
                completions.TryGetValue((ReviewQueueRules.SourceLearningPlan, key), out var completion);
                var mastery = LearningPlanRules.ComputeMastery(evidence, now, completion?.CompletedAt);
                if (mastery.EvidenceCount > 0
                    && mastery.NextReviewAt is { } masteryNext
                    && masteryNext > now
                    && (nextReviewAt is null || masteryNext < nextReviewAt))
                {
                    nextReviewAt = masteryNext;
                }

                if (!ReviewQueueRules.IsLearningPlanDue(evidence, now, completion?.CompletedAt))
                {
                    continue;
                }

                var dueAt = mastery.NextReviewAt!.Value;
                candidates.Add(new LearningPlanCandidate(
                    dueAt,
                    context.ProfileKey,
                    item.CompetencyKey,
                    key,
                    new ReviewItemView(
                        ReviewQueueRules.SourceLearningPlan,
                        key,
                        context.ProfileKey,
                        context.DisplayName,
                        item.CompetencyKey,
                        competency.DisplayName,
                        competency.DisplayName,
                        LearningPlanDescription,
                        dueAt,
                        null,
                        null,
                        null,
                        null)));
            }
        }

        IReadOnlyList<ReviewItemView> items = candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.ProfileKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.CompetencyKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.ItemKey, StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
        return (items, nextReviewAt);
    }

    private async Task<IReadOnlyList<ReviewItemView>> BuildQuizMissItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        List<DateTimeOffset> upcoming,
        CancellationToken ct)
    {
        var latestAttempts = await db.StudyQuizAttempts
            .AsNoTracking()
            .Where(attempt => attempt.Id == db.StudyQuizAttempts
                .Where(inner => inner.StudyLessonId == attempt.StudyLessonId)
                .OrderByDescending(inner => inner.CreatedAt)
                .ThenByDescending(inner => inner.Id)
                .Select(inner => inner.Id)
                .First())
            .Select(attempt => new { attempt.Id, attempt.StudyLessonId, attempt.Answers, attempt.CreatedAt })
            .ToListAsync(ct);
        var missedByLesson = new List<MissedAttempt>();
        foreach (var attempt in latestAttempts)
        {
            var missed = StudyService.MissedQuestionIds(StudyService.ReadAttemptResults(attempt.Answers));
            if (missed.Count > 0)
            {
                missedByLesson.Add(new MissedAttempt(attempt.StudyLessonId, attempt.CreatedAt, missed));
            }
        }

        if (missedByLesson.Count == 0)
        {
            return [];
        }

        var lessonIds = missedByLesson.Select(row => row.LessonId).Distinct().ToList();
        var lessons = await db.StudyLessons
            .AsNoTracking()
            .Where(lesson => lessonIds.Contains(lesson.Id))
            .Select(lesson => new { lesson.Id, lesson.StudyWorkspaceId, lesson.Title, lesson.Quiz })
            .ToListAsync(ct);
        var lessonsById = lessons.ToDictionary(lesson => lesson.Id);
        var quizMisses = new List<QuizMiss>();
        foreach (var missedAttempt in missedByLesson)
        {
            if (!lessonsById.TryGetValue(missedAttempt.LessonId, out var lesson))
            {
                continue;
            }

            var storedQuestions = StudyService.ReadQuiz(lesson.Quiz);
            var storedIds = storedQuestions
                .Select(question => question.Id)
                .ToHashSet(StringComparer.Ordinal);
            var validQuestionIds = missedAttempt.QuestionIds
                .Where(id => ReviewQueueRules.IsCanonicalQuestionId(id) && storedIds.Contains(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (validQuestionIds.Count == 0)
            {
                continue;
            }

            quizMisses.Add(new QuizMiss(
                missedAttempt.LessonId,
                lesson.StudyWorkspaceId,
                lesson.Title,
                missedAttempt.AttemptAt,
                validQuestionIds,
                storedQuestions));
        }

        if (quizMisses.Count == 0)
        {
            return [];
        }

        var workspaceIds = quizMisses.Select(row => row.WorkspaceId).Distinct().ToList();
        var workspaces = await db.StudyWorkspaces
            .AsNoTracking()
            .Where(workspace => workspaceIds.Contains(workspace.Id))
            .ToListAsync(ct);
        var workspacesById = workspaces.ToDictionary(workspace => workspace.Id);
        var linksByWorkspace = new Dictionary<
            Guid,
            (string? Key, string? DisplayName, string? CompetencyDisplayName)>();
        foreach (var workspaceId in workspaceIds)
        {
            if (!workspacesById.TryGetValue(workspaceId, out var workspace))
            {
                continue;
            }

            linksByWorkspace[workspaceId] = await StudyService.ResolveLinkAsync(
                db,
                workspace.CareerProfileId,
                workspace.CompetencyKey,
                ct);
        }

        var candidates = new List<QuizCandidate>();
        foreach (var miss in quizMisses)
        {
            if (!workspacesById.TryGetValue(miss.WorkspaceId, out var workspace)
                || !linksByWorkspace.TryGetValue(miss.WorkspaceId, out var link))
            {
                continue;
            }

            var profileResolved = link.Key is not null;
            var competencyKey = profileResolved && !string.IsNullOrEmpty(workspace.CompetencyKey)
                ? workspace.CompetencyKey
                : null;
            foreach (var questionId in miss.QuestionIds)
            {
                var key = ReviewQueueRules.QuizMissKey(miss.LessonId, questionId);
                completions.TryGetValue((ReviewQueueRules.SourceQuizMiss, key), out var completion);
                if (completion is not null
                    && ReviewQueueRules.IsFixedIntervalSuppressed(
                        completion.CompletedAt,
                        miss.AttemptAt,
                        completion.NextReviewAt,
                        now))
                {
                    upcoming.Add(completion.NextReviewAt);
                    continue;
                }

                var question = miss.QuizQuestions.FirstOrDefault(row => row.Id == questionId);
                var quizContent = question is null
                    || string.IsNullOrWhiteSpace(question.Prompt)
                    || question.Options.Count < 2
                        ? null
                        : new ReviewQuizQuestionView(question.Prompt, question.Options);
                candidates.Add(new QuizCandidate(
                    miss.AttemptAt,
                    miss.LessonId.ToString("D"),
                    questionId,
                    new ReviewItemView(
                        ReviewQueueRules.SourceQuizMiss,
                        key,
                        profileResolved ? link.Key : null,
                        profileResolved ? link.DisplayName : null,
                        competencyKey,
                        profileResolved ? link.CompetencyDisplayName : null,
                        miss.Title,
                        QuizMissDescription,
                        miss.AttemptAt,
                        null,
                        workspace.Id,
                        miss.LessonId,
                        questionId,
                        quizContent)));
            }
        }

        return candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.LessonSortKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.QuestionId, StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
    }

    private async Task<IReadOnlyList<ReviewItemView>> BuildDrillItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        List<DateTimeOffset> upcoming,
        CancellationToken ct)
    {
        var drillRows = await db.InterviewDrillProgress
            .AsNoTracking()
            .ToListAsync(ct);
        if (drillRows.Count == 0)
        {
            return [];
        }

        var profileContexts = new Dictionary<string, ProgressProfileContext?>(StringComparer.Ordinal);
        var competencyDisplays = new Dictionary<(string ProfileKey, string CompetencyKey), string?>();
        var candidates = new List<DrillCandidate>();
        foreach (var row in drillRows)
        {
            var entry = InterviewDrillCatalog.Find(row.ProfileKey, row.DrillId);
            if (entry is null || !InterviewDrillRatings.IsValid(row.Rating))
            {
                continue;
            }

            var key = ReviewQueueRules.DrillKey(row.ProfileKey, row.DrillId);
            completions.TryGetValue((ReviewQueueRules.SourceDrill, key), out var completion);
            var schedule = ScheduleRated(ReviewQueueRules.SourceDrill, row.Rating, row.UpdatedAt, completion);
            if (now < schedule.DueAt)
            {
                upcoming.Add(schedule.DueAt);
                continue;
            }

            if (!profileContexts.TryGetValue(row.ProfileKey, out var context))
            {
                context = await ProgressProfileContext.LoadAsync(db, row.ProfileKey, ct);
                profileContexts[row.ProfileKey] = context;
            }

            var profileDisplayName = context?.DisplayName ?? row.ProfileKey;
            string? competencyDisplayName;
            if (context is null)
            {
                competencyDisplayName = BehavioralThemes.DisplayName(entry.CompetencyKey) ?? entry.CompetencyKey;
            }
            else
            {
                var cacheKey = (row.ProfileKey, entry.CompetencyKey);
                if (!competencyDisplays.TryGetValue(cacheKey, out competencyDisplayName))
                {
                    competencyDisplayName = await db.ProfileCompetencies
                        .AsNoTracking()
                        .Where(link => link.CareerProfileVersionId == context.VersionId
                            && link.Competency.CompetencyKey == entry.CompetencyKey)
                        .Select(link => link.Competency.DisplayName)
                        .FirstOrDefaultAsync(ct);
                    competencyDisplays[cacheKey] = competencyDisplayName;
                }

                competencyDisplayName ??= BehavioralThemes.DisplayName(entry.CompetencyKey) ?? entry.CompetencyKey;
            }

            candidates.Add(new DrillCandidate(
                schedule.DueAt,
                row.ProfileKey,
                row.DrillId,
                new ReviewItemView(
                    ReviewQueueRules.SourceDrill,
                    key,
                    row.ProfileKey,
                    profileDisplayName,
                    entry.CompetencyKey,
                    competencyDisplayName,
                    entry.Title,
                    row.Rating == InterviewDrillRatings.NeedsPractice
                        ? DrillDescription
                        : RecalledDescription(row.Rating == InterviewDrillRatings.Strong ? "Strong" : "Solid"),
                    schedule.DueAt,
                    row.DrillId,
                    null,
                    null,
                    null)));
        }

        return candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.ProfileKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.DrillId, StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
    }

    private async Task<IReadOnlyList<ReviewItemView>> BuildPrepBankItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        List<DateTimeOffset> upcoming,
        CancellationToken ct)
    {
        var progressRows = await db.PrepBankProgress
            .AsNoTracking()
            .Where(row => row.Rating != null && row.RatedAt != null)
            .ToListAsync(ct);
        if (progressRows.Count == 0)
        {
            return [];
        }

        var profileContexts = new Dictionary<string, ProgressProfileContext?>(StringComparer.Ordinal);
        var banks = new Dictionary<string, PrepBankView?>(StringComparer.Ordinal);
        var candidates = new List<PrepBankCandidate>();
        foreach (var row in progressRows)
        {
            if (row.RatedAt is not { } ratedAt || !PrepBankRatings.IsValid(row.Rating))
            {
                continue;
            }

            completions.TryGetValue((ReviewQueueRules.SourcePrepBank, row.QuestionId), out var completion);
            var schedule = ScheduleRated(ReviewQueueRules.SourcePrepBank, row.Rating, ratedAt, completion);
            if (now < schedule.DueAt)
            {
                upcoming.Add(schedule.DueAt);
                continue;
            }

            if (!banks.TryGetValue(row.ProfileKey, out var bank))
            {
                bank = await prepBanks.GetAsync(row.ProfileKey, ct);
                banks[row.ProfileKey] = bank;
            }

            if (bank is null)
            {
                continue;
            }

            var item = bank.Items.FirstOrDefault(
                candidate => string.Equals(candidate.Id, row.QuestionId, StringComparison.Ordinal));
            if (item is null)
            {
                continue;
            }

            if (!profileContexts.TryGetValue(row.ProfileKey, out var context))
            {
                context = await ProgressProfileContext.LoadAsync(db, row.ProfileKey, ct);
                profileContexts[row.ProfileKey] = context;
            }

            candidates.Add(new PrepBankCandidate(
                schedule.DueAt,
                row.ProfileKey,
                item.CompetencyKey,
                row.QuestionId,
                new ReviewItemView(
                    ReviewQueueRules.SourcePrepBank,
                    row.QuestionId,
                    row.ProfileKey,
                    context?.DisplayName ?? row.ProfileKey,
                    item.CompetencyKey,
                    item.CompetencyDisplayName,
                    item.Question,
                    row.Rating == PrepBankRatings.NeedsPractice ? PrepBankDescription : RecalledDescription("Got it"),
                    schedule.DueAt,
                    null,
                    null,
                    null,
                    null,
                    null,
                    new ReviewPrepBankContentView(
                        item.ModelAnswer,
                        item.RubricSignal,
                        new ReviewPrepBankSourceView(
                            item.Source.Title,
                            item.Source.Publisher,
                            item.Source.Url)))));
        }

        return candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.ProfileKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.CompetencyKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.ItemKey, StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
    }

    private async Task<IReadOnlyList<ReviewItemView>> BuildGlossaryItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        List<DateTimeOffset> upcoming,
        CancellationToken ct)
    {
        var progressRows = await db.GlossaryTermProgresses
            .AsNoTracking()
            .Where(row => row.Rating != null && row.RatedAt != null)
            .ToListAsync(ct);
        if (progressRows.Count == 0)
        {
            return [];
        }

        var candidates = new List<GlossaryCandidate>();
        foreach (var row in progressRows)
        {
            if (row.RatedAt is not { } ratedAt
                || !ReviewQueueRules.IsValidRating(ReviewQueueRules.SourceGlossary, row.Rating))
            {
                continue;
            }

            var entry = GlossaryCatalog.All.FirstOrDefault(
                candidate => string.Equals(candidate.Id, row.TermId, StringComparison.Ordinal));
            if (entry is null)
            {
                continue;
            }

            completions.TryGetValue((ReviewQueueRules.SourceGlossary, row.TermId), out var completion);
            var schedule = ScheduleRated(ReviewQueueRules.SourceGlossary, row.Rating, ratedAt, completion);
            if (now < schedule.DueAt)
            {
                upcoming.Add(schedule.DueAt);
                continue;
            }

            candidates.Add(new GlossaryCandidate(
                schedule.DueAt,
                row.TermId,
                new ReviewItemView(
                    ReviewQueueRules.SourceGlossary,
                    row.TermId,
                    null,
                    null,
                    null,
                    null,
                    entry.Term,
                    row.Rating == GlossaryTermRatings.NeedsPractice ? GlossaryDescription : RecalledDescription("Got it"),
                    schedule.DueAt,
                    null,
                    null,
                    null,
                    null,
                    GlossaryContent: string.IsNullOrWhiteSpace(entry.Definition)
                        ? null
                        : new ReviewGlossaryContentView(
                            entry.Definition.Trim(),
                            string.IsNullOrWhiteSpace(entry.Example) ? null : entry.Example.Trim()))));
        }

        return candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.ItemKey, StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
    }

    private async Task<IReadOnlyList<ReviewItemView>> BuildExplainBackItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        List<DateTimeOffset> upcoming,
        CancellationToken ct)
    {
        var latestAttempts = await db.StudyExplainBackAttempts
            .AsNoTracking()
            .Where(attempt => attempt.Id == db.StudyExplainBackAttempts
                .Where(inner => inner.StudyLessonId == attempt.StudyLessonId
                    && inner.PromptId == attempt.PromptId)
                .OrderByDescending(inner => inner.CreatedAt)
                .ThenByDescending(inner => inner.Id)
                .Select(inner => inner.Id)
                .First())
            .Where(attempt => attempt.CheckedCount < attempt.KeyPointCount)
            .Select(attempt => new
            {
                attempt.StudyLessonId,
                attempt.PromptId,
                attempt.CreatedAt,
            })
            .ToListAsync(ct);
        if (latestAttempts.Count == 0)
        {
            return [];
        }

        var lessonIds = latestAttempts.Select(row => row.StudyLessonId).Distinct().ToList();
        var lessons = await db.StudyLessons
            .AsNoTracking()
            .Where(lesson => lessonIds.Contains(lesson.Id))
            .Select(lesson => new { lesson.Id, lesson.StudyWorkspaceId, lesson.Title, lesson.ExplainBack })
            .ToListAsync(ct);
        var lessonsById = lessons.ToDictionary(lesson => lesson.Id);
        var explainBacks = new List<ExplainBackCandidate>();
        foreach (var attempt in latestAttempts)
        {
            if (!lessonsById.TryGetValue(attempt.StudyLessonId, out var lesson)
                || !ReviewQueueRules.IsCanonicalExplainBackPromptId(attempt.PromptId))
            {
                continue;
            }

            var storedPrompt = StudyService.ReadExplainBack(lesson.ExplainBack)
                .FirstOrDefault(prompt => string.Equals(prompt.Id, attempt.PromptId, StringComparison.Ordinal));
            if (storedPrompt is null || storedPrompt.KeyPoints.Count is < 2 or > 5)
            {
                continue;
            }

            var key = ReviewQueueRules.ExplainBackKey(attempt.StudyLessonId, attempt.PromptId);
            completions.TryGetValue((ReviewQueueRules.SourceExplainBack, key), out var completion);
            if (completion is not null
                && ReviewQueueRules.IsFixedIntervalSuppressed(
                    completion.CompletedAt,
                    attempt.CreatedAt,
                    completion.NextReviewAt,
                    now))
            {
                upcoming.Add(completion.NextReviewAt);
                continue;
            }

            explainBacks.Add(new ExplainBackCandidate(
                attempt.StudyLessonId,
                lesson.StudyWorkspaceId,
                lesson.Title,
                attempt.PromptId,
                attempt.CreatedAt,
                storedPrompt));
        }

        if (explainBacks.Count == 0)
        {
            return [];
        }

        var workspaceIds = explainBacks.Select(row => row.WorkspaceId).Distinct().ToList();
        var workspaces = await db.StudyWorkspaces
            .AsNoTracking()
            .Where(workspace => workspaceIds.Contains(workspace.Id))
            .ToListAsync(ct);
        var workspacesById = workspaces.ToDictionary(workspace => workspace.Id);
        var linksByWorkspace = new Dictionary<
            Guid,
            (string? Key, string? DisplayName, string? CompetencyDisplayName)>();
        foreach (var workspaceId in workspaceIds)
        {
            if (!workspacesById.TryGetValue(workspaceId, out var workspace))
            {
                continue;
            }

            linksByWorkspace[workspaceId] = await StudyService.ResolveLinkAsync(
                db,
                workspace.CareerProfileId,
                workspace.CompetencyKey,
                ct);
        }

        var candidates = new List<ExplainBackItemCandidate>();
        foreach (var explainBack in explainBacks)
        {
            if (!workspacesById.TryGetValue(explainBack.WorkspaceId, out var workspace)
                || !linksByWorkspace.TryGetValue(explainBack.WorkspaceId, out var link))
            {
                continue;
            }

            var profileResolved = link.Key is not null;
            var competencyKey = profileResolved && !string.IsNullOrEmpty(workspace.CompetencyKey)
                ? workspace.CompetencyKey
                : null;
            var key = ReviewQueueRules.ExplainBackKey(explainBack.LessonId, explainBack.PromptId);
            candidates.Add(new ExplainBackItemCandidate(
                explainBack.AttemptAt,
                explainBack.LessonId.ToString("D"),
                explainBack.PromptId,
                new ReviewItemView(
                    ReviewQueueRules.SourceExplainBack,
                    key,
                    profileResolved ? link.Key : null,
                    profileResolved ? link.DisplayName : null,
                    competencyKey,
                    profileResolved ? link.CompetencyDisplayName : null,
                    explainBack.Title,
                    ExplainBackDescription,
                    explainBack.AttemptAt,
                    null,
                    workspace.Id,
                    explainBack.LessonId,
                    null,
                    null,
                    null,
                    explainBack.PromptId,
                    new ReviewExplainBackContentView(
                        explainBack.Prompt.Prompt,
                        explainBack.Prompt.KeyPoints,
                        explainBack.Prompt.ModelAnswer))));
        }

        return candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.LessonSortKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.PromptId, StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
    }

    private async Task<IReadOnlyList<ReviewItemView>> BuildCodingAttemptItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        List<DateTimeOffset> upcoming,
        CancellationToken ct)
    {
        var latestAttempts = await db.CodingAttempts
            .AsNoTracking()
            .Where(attempt => attempt.Id == db.CodingAttempts
                .Where(inner => inner.CareerProfileKey == attempt.CareerProfileKey
                    && inner.ChallengeKey == attempt.ChallengeKey)
                .OrderByDescending(inner => inner.CreatedAt)
                .ThenByDescending(inner => inner.Id)
                .Select(inner => inner.Id)
                .First())
            .Where(attempt => attempt.Status != "passed" || attempt.Rating != null)
            .Select(attempt => new
            {
                attempt.CareerProfileKey,
                attempt.ChallengeKey,
                attempt.Status,
                attempt.Rating,
                attempt.PassedTests,
                attempt.TotalTests,
                attempt.CreatedAt,
            })
            .ToListAsync(ct);
        if (latestAttempts.Count == 0)
        {
            return [];
        }

        var candidates = new List<CodingAttemptCandidate>();
        foreach (var attempt in latestAttempts)
        {
            var entry = CodingChallengeCatalog.Find(attempt.ChallengeKey);
            if (entry is null
                || !string.Equals(entry.Challenge.CareerProfileKey, attempt.CareerProfileKey, StringComparison.Ordinal))
            {
                continue;
            }

            var key = ReviewQueueRules.CodingAttemptKey(attempt.CareerProfileKey, attempt.ChallengeKey);
            completions.TryGetValue((ReviewQueueRules.SourceCodingAttempt, key), out var completion);
            var passed = attempt.Status == "passed";
            var dueAt = ReviewQueueRules.CodingDueAt(
                passed,
                attempt.Rating,
                attempt.CreatedAt,
                completion?.CompletedAt,
                completion?.NextReviewAt);
            if (dueAt is null)
            {
                continue;
            }

            if (completion is not null && now < dueAt)
            {
                upcoming.Add(dueAt.Value);
                continue;
            }

            var description = passed
                ? $"You passed the tests and rated this {(attempt.Rating == CodingAttemptRatings.GotIt ? "Got it" : "Needs practice")}."
                : attempt.TotalTests > 0
                    ? $"Latest attempt passed {attempt.PassedTests} of {attempt.TotalTests} tests."
                    : "Latest attempt did not run its tests.";
            candidates.Add(new CodingAttemptCandidate(
                attempt.CreatedAt,
                attempt.CareerProfileKey,
                attempt.ChallengeKey,
                new ReviewItemView(
                    ReviewQueueRules.SourceCodingAttempt,
                    key,
                    attempt.CareerProfileKey,
                    entry.Challenge.CareerProfileDisplayName,
                    null,
                    null,
                    entry.Challenge.Title,
                    description,
                    attempt.CreatedAt,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    attempt.ChallengeKey,
                    null,
                    null,
                    null)));
        }

        return candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.ProfileKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.ChallengeKey, StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
    }

    private IQueryable<PracticeDrill> LatestEvaluatedDrills() =>
        db.PracticeDrills
            .AsNoTracking()
            .Where(drill => drill.Status == PracticeDrillStatuses.Evaluated
                && drill.Id == db.PracticeDrills
                    .Where(inner =>
                        inner.Status == PracticeDrillStatuses.Evaluated
                        && ((drill.SourceTurnId != null && inner.SourceTurnId == drill.SourceTurnId)
                            || (drill.SourceTurnId == null
                                && drill.SourcePrepBriefId != null
                                && inner.SourceTurnId == null
                                && inner.SourcePrepBriefId == drill.SourcePrepBriefId
                                && inner.SourceQuestionIndex == drill.SourceQuestionIndex)
                            || (drill.SourceJobInterviewQuestionId != null
                                && inner.SourceJobInterviewQuestionId == drill.SourceJobInterviewQuestionId)
                            || (drill.SourceTurnId == null
                                && drill.SourcePrepBriefId == null
                                && drill.SourceJobInterviewQuestionId == null
                                && inner.Id == drill.Id)))
                    .OrderByDescending(inner => inner.EvaluatedAt ?? inner.UpdatedAt)
                    .ThenByDescending(inner => inner.Id)
                    .Select(inner => inner.Id)
                    .First());

    private async Task<IReadOnlyList<ReviewItemView>> BuildPracticeDrillItemsAsync(
        DateTimeOffset now,
        IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions,
        List<DateTimeOffset> upcoming,
        CancellationToken ct)
    {
        var drills = await LatestEvaluatedDrills()
            .Select(drill => new
            {
                drill.Id,
                drill.SourceInterviewId,
                drill.SourceTurnId,
                drill.SourcePrepBriefId,
                drill.SourceQuestionIndex,
                drill.SourceJobInterviewQuestionId,
                drill.CareerProfileId,
                drill.CareerProfileVersionId,
                drill.CompetencyKey,
                drill.Question,
                drill.Evaluation,
                drill.EvaluatedAt,
                drill.UpdatedAt,
            })
            .ToListAsync(ct);
        if (drills.Count == 0)
        {
            return [];
        }

        var profileKeys = new Dictionary<Guid, string?>();
        var profileDisplays = new Dictionary<Guid, string?>();
        var competencyDisplays = new Dictionary<(Guid VersionId, string CompetencyKey), string?>();
        var jobDescriptionIds = new Dictionary<Guid, Guid?>();
        var candidates = new List<PracticeDrillCandidate>();
        foreach (var drill in drills)
        {
            if (!ReviewQueueRules.IsWeakPracticeDrillEvaluation(drill.Evaluation))
            {
                continue;
            }

            var evaluatedAt = drill.EvaluatedAt ?? drill.UpdatedAt;
            var key = ReviewQueueRules.PracticeDrillKey(drill.Id);
            completions.TryGetValue((ReviewQueueRules.SourcePracticeDrill, key), out var completion);
            if (completion is not null
                && ReviewQueueRules.IsFixedIntervalSuppressed(
                    completion.CompletedAt,
                    evaluatedAt,
                    completion.NextReviewAt,
                    now))
            {
                upcoming.Add(completion.NextReviewAt);
                continue;
            }

            if (!profileKeys.TryGetValue(drill.CareerProfileId, out var profileKey))
            {
                profileKey = await db.CareerProfiles
                    .AsNoTracking()
                    .Where(row => row.Id == drill.CareerProfileId)
                    .Select(row => row.ProfileKey)
                    .FirstOrDefaultAsync(ct);
                profileKeys[drill.CareerProfileId] = profileKey;
            }

            if (!profileDisplays.TryGetValue(drill.CareerProfileVersionId, out var profileDisplayName))
            {
                profileDisplayName = await db.CareerProfileVersions
                    .AsNoTracking()
                    .Where(row => row.Id == drill.CareerProfileVersionId)
                    .Select(row => row.DisplayName)
                    .FirstOrDefaultAsync(ct);
                profileDisplays[drill.CareerProfileVersionId] = profileDisplayName;
            }

            string? competencyKey;
            string? competencyDisplayName;
            Guid? sourceJobDescriptionId = null;
            if (drill.SourcePrepBriefId is not null)
            {
                competencyKey = null;
                competencyDisplayName = "Prep brief question";
                if (!jobDescriptionIds.TryGetValue(drill.SourcePrepBriefId.Value, out sourceJobDescriptionId))
                {
                    sourceJobDescriptionId = await (
                        from brief in db.PrepBriefs.AsNoTracking()
                        join version in db.JobDescriptionVersions.AsNoTracking()
                            on brief.JobDescriptionVersionId equals version.Id
                        join job in db.JobDescriptions.AsNoTracking()
                            on version.JobDescriptionId equals job.Id
                        where brief.Id == drill.SourcePrepBriefId.Value
                        select (Guid?)job.Id).FirstOrDefaultAsync(ct);
                    jobDescriptionIds[drill.SourcePrepBriefId.Value] = sourceJobDescriptionId;
                }
            }
            else if (drill.SourceJobInterviewQuestionId is not null
                && RealQuestionDrills.KeyName(drill.CompetencyKey) is { } keyName)
            {
                competencyKey = drill.CompetencyKey == "prep-brief" ? null : drill.CompetencyKey;
                competencyDisplayName = keyName;
            }
            else
            {
                competencyKey = string.IsNullOrEmpty(drill.CompetencyKey) ? null : drill.CompetencyKey;
                if (competencyKey is null)
                {
                    competencyDisplayName = null;
                }
                else
                {
                    var cacheKey = (drill.CareerProfileVersionId, competencyKey);
                    if (!competencyDisplays.TryGetValue(cacheKey, out competencyDisplayName))
                    {
                        competencyDisplayName = await (
                            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
                            join competency in db.CareerCompetencies.AsNoTracking()
                                on profileCompetency.CompetencyId equals competency.Id
                            where profileCompetency.CareerProfileVersionId == drill.CareerProfileVersionId
                                && competency.CompetencyKey == competencyKey
                            select competency.DisplayName).FirstOrDefaultAsync(ct);
                        competencyDisplays[cacheKey] = competencyDisplayName;
                    }

                    competencyDisplayName ??= BehavioralThemes.DisplayName(competencyKey) ?? competencyKey;
                }
            }

            candidates.Add(new PracticeDrillCandidate(
                evaluatedAt,
                drill.Id,
                new ReviewItemView(
                    ReviewQueueRules.SourcePracticeDrill,
                    key,
                    profileKey,
                    profileDisplayName,
                    competencyKey,
                    competencyDisplayName,
                    drill.Question.Trim(),
                    "Scored below target in your latest practice drill.",
                    evaluatedAt,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    drill.Id,
                    drill.SourcePrepBriefId is null ? drill.SourceInterviewId : null,
                    sourceJobDescriptionId)));
        }

        return candidates
            .OrderBy(candidate => candidate.DueAt)
            .ThenBy(candidate => candidate.DrillId.ToString("D"), StringComparer.Ordinal)
            .Select(candidate => candidate.Item)
            .ToList();
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompleteExplainBackAsync(
        string canonicalKey,
        string? outcome,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var colon = canonicalKey.IndexOf(':');
        if (colon <= 0 || !Guid.TryParse(canonicalKey[..colon], out var lessonId))
        {
            return NotFound();
        }

        var promptId = canonicalKey[(colon + 1)..];
        if (!ReviewQueueRules.IsCanonicalExplainBackPromptId(promptId))
        {
            return NotFound();
        }

        var lesson = await db.StudyLessons
            .AsNoTracking()
            .Where(row => row.Id == lessonId)
            .Select(row => new { row.Id, row.ExplainBack })
            .FirstOrDefaultAsync(ct);
        if (lesson is null)
        {
            return NotFound();
        }

        var storedPrompt = StudyService.ReadExplainBack(lesson.ExplainBack)
            .FirstOrDefault(prompt => string.Equals(prompt.Id, promptId, StringComparison.Ordinal));
        if (storedPrompt is null || storedPrompt.KeyPoints.Count is < 2 or > 5)
        {
            return NotFound();
        }

        var attempt = await db.StudyExplainBackAttempts
            .AsNoTracking()
            .Where(row => row.StudyLessonId == lessonId && row.PromptId == promptId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => new { row.CheckedCount, row.KeyPointCount, row.CreatedAt })
            .FirstOrDefaultAsync(ct);
        if (attempt is null || attempt.CheckedCount >= attempt.KeyPointCount)
        {
            return NotFound();
        }

        var completion = await FindCompletionAsync(ReviewQueueRules.SourceExplainBack, canonicalKey, ct);
        if (completion is not null
            && ReviewQueueRules.IsFixedIntervalSuppressed(
                completion.CompletedAt,
                attempt.CreatedAt,
                completion.NextReviewAt,
                now))
        {
            return Ok(completion);
        }

        var (explainBackNext, explainBackStep) = ActionSchedule(
            outcome,
            now,
            ReviewQueueRules.AttemptBaseStep(attempt.CreatedAt, completion?.CompletedAt, completion?.Step ?? 0),
            completion);
        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourceExplainBack,
            canonicalKey,
            now,
            explainBackNext,
            explainBackStep,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompleteCodingAttemptAsync(
        string canonicalKey,
        string? outcome,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var colon = canonicalKey.IndexOf(':');
        if (colon <= 0)
        {
            return NotFound();
        }

        var profileKey = canonicalKey[..colon];
        var challengeKey = canonicalKey[(colon + 1)..];
        var entry = CodingChallengeCatalog.Find(challengeKey);
        if (entry is null
            || !string.Equals(entry.Challenge.CareerProfileKey, profileKey, StringComparison.Ordinal))
        {
            return NotFound();
        }

        var latest = await db.CodingAttempts
            .AsNoTracking()
            .Where(row => row.CareerProfileKey == profileKey && row.ChallengeKey == challengeKey)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => new { row.Status, row.Rating, row.CreatedAt })
            .FirstOrDefaultAsync(ct);
        if (latest is null)
        {
            return NotFound();
        }

        var passed = latest.Status == "passed";
        var completion = await FindCompletionAsync(ReviewQueueRules.SourceCodingAttempt, canonicalKey, ct);
        var dueAt = ReviewQueueRules.CodingDueAt(
            passed,
            latest.Rating,
            latest.CreatedAt,
            completion?.CompletedAt,
            completion?.NextReviewAt);
        if (dueAt is null)
        {
            return NotFound();
        }

        if (completion is not null && now < dueAt)
        {
            return Ok(completion);
        }

        // A passed rated item keeps its step here; only a new rating moves it on the ladder.
        var (codingNext, codingStep) = ActionSchedule(outcome, now, passed ? completion!.Step : 0, completion);
        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourceCodingAttempt,
            canonicalKey,
            now,
            codingNext,
            codingStep,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompletePracticeDrillAsync(
        string canonicalKey,
        string? outcome,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!Guid.TryParse(canonicalKey, out var drillId))
        {
            return NotFound();
        }

        var drill = await LatestEvaluatedDrills()
            .Where(row => row.Id == drillId)
            .Select(row => new { row.Evaluation, row.EvaluatedAt, row.UpdatedAt })
            .FirstOrDefaultAsync(ct);
        if (drill is null || !ReviewQueueRules.IsWeakPracticeDrillEvaluation(drill.Evaluation))
        {
            return NotFound();
        }

        var evaluatedAt = drill.EvaluatedAt ?? drill.UpdatedAt;
        var completion = await FindCompletionAsync(ReviewQueueRules.SourcePracticeDrill, canonicalKey, ct);
        if (completion is not null
            && ReviewQueueRules.IsFixedIntervalSuppressed(
                completion.CompletedAt,
                evaluatedAt,
                completion.NextReviewAt,
                now))
        {
            return Ok(completion);
        }

        var (practiceNext, practiceStep) = ActionSchedule(outcome, now, 0, completion);
        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourcePracticeDrill,
            canonicalKey,
            now,
            practiceNext,
            practiceStep,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompleteLearningPlanAsync(
        string canonicalKey,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!Guid.TryParse(canonicalKey, out var itemId))
        {
            return NotFound();
        }

        var item = await db.LearningPlanItems
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == itemId && row.Status == "active", ct);
        if (item is null)
        {
            return NotFound();
        }

        var profileKey = await db.CareerProfiles
            .AsNoTracking()
            .Where(profile => profile.Id == item.CareerProfileId)
            .Select(profile => profile.ProfileKey)
            .FirstOrDefaultAsync(ct);
        if (profileKey is null)
        {
            return NotFound();
        }

        var context = await ProgressProfileContext.LoadAsync(db, profileKey, ct);
        if (context is null)
        {
            return NotFound();
        }

        var competencies = await learningPlans.LoadCompetenciesAsync(context, ct);
        var metadata = competencies.ToDictionary(row => row.CompetencyKey, StringComparer.Ordinal);
        if (!metadata.ContainsKey(item.CompetencyKey))
        {
            return NotFound();
        }

        var evidenceByCompetency = await learningPlans.LoadEvidenceAsync(context, metadata, competencies, ct);
        var evidence = evidenceByCompetency.GetValueOrDefault(item.CompetencyKey) ?? [];
        var completion = await FindCompletionAsync(ReviewQueueRules.SourceLearningPlan, canonicalKey, ct);
        if (completion is not null
            && ReviewQueueRules.IsLearningPlanCompletionActive(evidence, now, completion.CompletedAt))
        {
            return Ok(completion);
        }

        if (!ReviewQueueRules.IsLearningPlanDue(evidence, now, completion?.CompletedAt))
        {
            return NotFound();
        }

        var mastery = LearningPlanRules.ComputeMastery(evidence, now, completion?.CompletedAt);
        var nextReviewAt = now + LearningPlanRules.ReviewInterval(mastery.EvidenceCount, mastery.MasteryScore);
        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourceLearningPlan,
            canonicalKey,
            now,
            nextReviewAt,
            completion?.Step ?? 0,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompleteQuizMissAsync(
        string canonicalKey,
        string? outcome,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var colon = canonicalKey.IndexOf(':');
        if (colon <= 0
            || !Guid.TryParse(canonicalKey[..colon], out var lessonId))
        {
            return NotFound();
        }

        var questionId = canonicalKey[(colon + 1)..];
        var lesson = await db.StudyLessons
            .AsNoTracking()
            .Where(row => row.Id == lessonId)
            .Select(row => new { row.Id, row.Quiz })
            .FirstOrDefaultAsync(ct);
        if (lesson is null)
        {
            return NotFound();
        }

        var attempt = await db.StudyQuizAttempts
            .AsNoTracking()
            .Where(row => row.StudyLessonId == lessonId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => new { row.Answers, row.CreatedAt })
            .FirstOrDefaultAsync(ct);
        if (attempt is null)
        {
            return NotFound();
        }

        var missed = StudyService.MissedQuestionIds(StudyService.ReadAttemptResults(attempt.Answers));
        if (!missed.Contains(questionId, StringComparer.Ordinal))
        {
            return NotFound();
        }

        var storedIds = StudyService.ReadQuiz(lesson.Quiz)
            .Select(question => question.Id)
            .ToHashSet(StringComparer.Ordinal);
        if (!storedIds.Contains(questionId))
        {
            return NotFound();
        }

        var completion = await FindCompletionAsync(ReviewQueueRules.SourceQuizMiss, canonicalKey, ct);
        if (completion is not null
            && ReviewQueueRules.IsFixedIntervalSuppressed(
                completion.CompletedAt,
                attempt.CreatedAt,
                completion.NextReviewAt,
                now))
        {
            return Ok(completion);
        }

        var (quizNext, quizStep) = ActionSchedule(
            outcome,
            now,
            ReviewQueueRules.AttemptBaseStep(attempt.CreatedAt, completion?.CompletedAt, completion?.Step ?? 0),
            completion);
        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourceQuizMiss,
            canonicalKey,
            now,
            quizNext,
            quizStep,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompleteDrillAsync(
        string canonicalKey,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var colon = canonicalKey.IndexOf(':');
        if (colon <= 0)
        {
            return NotFound();
        }

        var profileKey = canonicalKey[..colon];
        var drillId = canonicalKey[(colon + 1)..];
        if (InterviewDrillCatalog.Find(profileKey, drillId) is null)
        {
            return NotFound();
        }

        var row = await db.InterviewDrillProgress
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.ProfileKey == profileKey
                    && item.DrillId == drillId
                    && item.Rating == InterviewDrillRatings.NeedsPractice,
                ct);
        if (row is null)
        {
            return NotFound();
        }

        var completion = await FindCompletionAsync(ReviewQueueRules.SourceDrill, canonicalKey, ct);
        if (completion is not null
            && ReviewQueueRules.IsFixedIntervalSuppressed(
                completion.CompletedAt,
                row.UpdatedAt,
                completion.NextReviewAt,
                now))
        {
            return Ok(completion);
        }

        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourceDrill,
            canonicalKey,
            now,
            now + ReviewQueueRules.WeakReviewInterval,
            completion?.Step ?? 0,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompleteGlossaryAsync(
        string canonicalKey,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!GlossaryCatalog.All.Any(entry => string.Equals(entry.Id, canonicalKey, StringComparison.Ordinal)))
        {
            return NotFound();
        }

        var row = await db.GlossaryTermProgresses
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.TermId == canonicalKey
                    && item.Rating == GlossaryTermRatings.NeedsPractice
                    && item.RatedAt != null,
                ct);
        if (row is null || row.RatedAt is not { } ratedAt)
        {
            return NotFound();
        }

        var completion = await FindCompletionAsync(ReviewQueueRules.SourceGlossary, canonicalKey, ct);
        if (completion is not null
            && ReviewQueueRules.IsFixedIntervalSuppressed(
                completion.CompletedAt,
                ratedAt,
                completion.NextReviewAt,
                now))
        {
            return Ok(completion);
        }

        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourceGlossary,
            canonicalKey,
            now,
            now + ReviewQueueRules.WeakReviewInterval,
            completion?.Step ?? 0,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompletePrepBankAsync(
        string canonicalKey,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var progressRows = await db.PrepBankProgress
            .AsNoTracking()
            .Where(item => item.QuestionId == canonicalKey
                && item.Rating == PrepBankRatings.NeedsPractice)
            .ToListAsync(ct);
        if (progressRows.Count == 0)
        {
            return NotFound();
        }

        DateTimeOffset? ratedAt = null;
        foreach (var row in progressRows)
        {
            if (row.RatedAt is not { } candidateRatedAt)
            {
                continue;
            }

            var bank = await prepBanks.GetAsync(row.ProfileKey, ct);
            if (bank is not null
                && bank.Items.Any(item => string.Equals(item.Id, canonicalKey, StringComparison.Ordinal)))
            {
                ratedAt = candidateRatedAt;
                break;
            }
        }

        if (ratedAt is not { } matchedRatedAt)
        {
            return NotFound();
        }

        var completion = await FindCompletionAsync(ReviewQueueRules.SourcePrepBank, canonicalKey, ct);
        if (completion is not null
            && ReviewQueueRules.IsFixedIntervalSuppressed(
                completion.CompletedAt,
                matchedRatedAt,
                completion.NextReviewAt,
                now))
        {
            return Ok(completion);
        }

        return await UpsertAsync(
            completion,
            ReviewQueueRules.SourcePrepBank,
            canonicalKey,
            now,
            now + ReviewQueueRules.WeakReviewInterval,
            completion?.Step ?? 0,
            ct);
    }

    private async Task<DocumentOutcome<ReviewCompletionView>> CompleteRatedAsync(
        string source,
        string canonicalKey,
        string? rating,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var target = source switch
        {
            ReviewQueueRules.SourceDrill => await FindDrillTargetAsync(canonicalKey, ct),
            ReviewQueueRules.SourceGlossary => await FindGlossaryTargetAsync(canonicalKey, ct),
            _ => await FindPrepBankTargetAsync(canonicalKey, ct),
        };
        if (target is null)
        {
            return NotFound();
        }

        var completion = await FindCompletionAsync(source, canonicalKey, ct);
        var prior = ScheduleRated(source, target.Rating, target.RatedAt, completion);
        if (now < prior.DueAt)
        {
            // Not in today's review: replay an identical request and refuse anything else, so a repeated
            // request can never climb the ladder twice.
            return completion is not null && (rating is null || string.Equals(rating, target.Rating, StringComparison.Ordinal))
                ? Ok(completion)
                : NotFound();
        }

        if (rating is null)
        {
            return await UpsertAsync(
                completion,
                source,
                canonicalKey,
                now,
                ReviewQueueRules.SkipUntil(now),
                prior.Step,
                ct);
        }

        var step = ReviewQueueRules.NextStep(prior.Step, ReviewQueueRules.IsRecalledRating(source, rating));
        target.Apply(rating, now);
        return await UpsertAsync(
            completion,
            source,
            canonicalKey,
            now,
            ReviewQueueRules.LadderDueAt(now, step),
            step,
            ct);
    }

    private async Task<RatedTarget?> FindDrillTargetAsync(string canonicalKey, CancellationToken ct)
    {
        var colon = canonicalKey.IndexOf(':');
        if (colon <= 0)
        {
            return null;
        }

        var profileKey = canonicalKey[..colon];
        var drillId = canonicalKey[(colon + 1)..];
        if (InterviewDrillCatalog.Find(profileKey, drillId) is null)
        {
            return null;
        }

        var row = await db.InterviewDrillProgress
            .FirstOrDefaultAsync(item => item.ProfileKey == profileKey && item.DrillId == drillId, ct);
        if (row is null || !InterviewDrillRatings.IsValid(row.Rating))
        {
            return null;
        }

        return new RatedTarget(row.Rating, row.UpdatedAt, (rating, at) =>
        {
            row.Rating = rating;
            row.UpdatedAt = at;
        });
    }

    private async Task<RatedTarget?> FindPrepBankTargetAsync(string canonicalKey, CancellationToken ct)
    {
        var rows = await db.PrepBankProgress
            .Where(item => item.QuestionId == canonicalKey && item.Rating != null && item.RatedAt != null)
            .ToListAsync(ct);
        foreach (var row in rows)
        {
            if (row.RatedAt is not { } ratedAt || !PrepBankRatings.IsValid(row.Rating))
            {
                continue;
            }

            var bank = await prepBanks.GetAsync(row.ProfileKey, ct);
            if (bank is null
                || !bank.Items.Any(item => string.Equals(item.Id, canonicalKey, StringComparison.Ordinal)))
            {
                continue;
            }

            return new RatedTarget(row.Rating, ratedAt, (rating, at) =>
            {
                if (!string.Equals(row.Rating, rating, StringComparison.Ordinal))
                {
                    row.Rating = rating;
                    row.RatedAt = at;
                }

                row.UpdatedAt = at;
            });
        }

        return null;
    }

    private async Task<RatedTarget?> FindGlossaryTargetAsync(string canonicalKey, CancellationToken ct)
    {
        if (!GlossaryCatalog.All.Any(entry => string.Equals(entry.Id, canonicalKey, StringComparison.Ordinal)))
        {
            return null;
        }

        var row = await db.GlossaryTermProgresses
            .FirstOrDefaultAsync(item => item.TermId == canonicalKey && item.Rating != null && item.RatedAt != null, ct);
        if (row?.RatedAt is not { } ratedAt
            || !ReviewQueueRules.IsValidRating(ReviewQueueRules.SourceGlossary, row.Rating))
        {
            return null;
        }

        return new RatedTarget(row.Rating, ratedAt, (rating, at) =>
        {
            if (!string.Equals(row.Rating, rating, StringComparison.Ordinal))
            {
                row.Rating = rating;
                row.RatedAt = at;
            }

            row.UpdatedAt = at;
        });
    }

    private static (DateTimeOffset NextReviewAt, int Step) ActionSchedule(
        string? outcome,
        DateTimeOffset now,
        int baseStep,
        ReviewCompletion? completion)
    {
        if (outcome is null)
        {
            return (now + ReviewQueueRules.WeakReviewInterval, completion?.Step ?? 0);
        }

        if (outcome == ReviewQueueRules.OutcomeSkip)
        {
            return (ReviewQueueRules.SkipUntil(now), ReviewQueueRules.ClampStep(baseStep));
        }

        var step = ReviewQueueRules.NextStep(baseStep, outcome == ReviewQueueRules.OutcomeRecalled);
        return (ReviewQueueRules.LadderDueAt(now, step), step);
    }

    private static string RecalledDescription(string ratingLabel) =>
        $"Rated {ratingLabel}.{RecalledDescriptionSuffix}";

    /// <summary>
    /// The date Today's review will use for a just-saved rating; null when nothing is rated.
    /// </summary>
    internal static async Task<DateTimeOffset?> NextReviewAtAsync(
        AppDbContext db,
        string source,
        string itemKey,
        string? rating,
        DateTimeOffset? ratedAt,
        CancellationToken ct)
    {
        if (rating is null || ratedAt is not { } at)
        {
            return null;
        }

        var completion = await db.ReviewCompletions
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Source == source && row.ItemKey == itemKey, ct);
        return ScheduleRated(source, rating, at, completion).DueAt;
    }

    private static ReviewSchedule ScheduleRated(
        string source,
        string? rating,
        DateTimeOffset ratedAt,
        ReviewCompletion? completion) =>
        ReviewQueueRules.ScheduleRated(
            ReviewQueueRules.IsRecalledRating(source, rating),
            ratedAt,
            completion?.CompletedAt,
            completion?.NextReviewAt,
            completion?.Step ?? 0);

    private Task<ReviewCompletion?> FindCompletionAsync(string source, string canonicalKey, CancellationToken ct) =>
        db.ReviewCompletions.FirstOrDefaultAsync(
            completion => completion.Source == source && completion.ItemKey == canonicalKey,
            ct);

    private async Task<DocumentOutcome<ReviewCompletionView>> UpsertAsync(
        ReviewCompletion? completion,
        string source,
        string canonicalKey,
        DateTimeOffset now,
        DateTimeOffset nextReviewAt,
        int step,
        CancellationToken ct)
    {
        if (completion is not null)
        {
            completion.CompletedAt = now;
            completion.NextReviewAt = nextReviewAt;
            completion.Step = ReviewQueueRules.ClampStep(step);
            await db.SaveChangesAsync(ct);
            return Ok(completion);
        }

        var created = new ReviewCompletion
        {
            Id = Guid.NewGuid(),
            Source = source,
            ItemKey = canonicalKey,
            CompletedAt = now,
            NextReviewAt = nextReviewAt,
            Step = ReviewQueueRules.ClampStep(step),
        };
        db.ReviewCompletions.Add(created);
        try
        {
            await db.SaveChangesAsync(ct);
            return Ok(created);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // A concurrent insert won the unique key; drop the failed insert and update that row.
            db.Entry(created).State = EntityState.Detached;
            var winner = await FindCompletionAsync(source, canonicalKey, ct);
            if (winner is null)
            {
                throw;
            }

            winner.CompletedAt = now;
            winner.NextReviewAt = nextReviewAt;
            winner.Step = ReviewQueueRules.ClampStep(step);
            await db.SaveChangesAsync(ct);
            return Ok(winner);
        }
    }

    private static DocumentOutcome<ReviewCompletionView> Ok(ReviewCompletion completion) =>
        new DocumentOutcome<ReviewCompletionView>.Ok(
            new ReviewCompletionView(
                completion.Source,
                completion.ItemKey,
                completion.CompletedAt,
                completion.NextReviewAt,
                completion.Step));

    private static DocumentOutcome<ReviewCompletionView> NotFound() =>
        new DocumentOutcome<ReviewCompletionView>.Failed(
            ReviewQueueErrors.ReviewItemNotFound.Status,
            ReviewQueueErrors.ReviewItemNotFound.Code,
            ReviewQueueErrors.ReviewItemNotFound.Detail);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: "23505" };

    private sealed record RatedTarget(string? Rating, DateTimeOffset RatedAt, Action<string, DateTimeOffset> Apply);

    private sealed record LearningPlanCandidate(
        DateTimeOffset DueAt,
        string ProfileKey,
        string CompetencyKey,
        string ItemKey,
        ReviewItemView Item);

    private sealed record MissedAttempt(
        Guid LessonId,
        DateTimeOffset AttemptAt,
        IReadOnlyList<string> QuestionIds);

    private sealed record QuizMiss(
        Guid LessonId,
        Guid WorkspaceId,
        string Title,
        DateTimeOffset AttemptAt,
        IReadOnlyList<string> QuestionIds,
        IReadOnlyList<StoredStudyQuizQuestion> QuizQuestions);

    private sealed record QuizCandidate(
        DateTimeOffset DueAt,
        string LessonSortKey,
        string QuestionId,
        ReviewItemView Item);

    private sealed record DrillCandidate(
        DateTimeOffset DueAt,
        string ProfileKey,
        string DrillId,
        ReviewItemView Item);

    private sealed record PrepBankCandidate(
        DateTimeOffset DueAt,
        string ProfileKey,
        string CompetencyKey,
        string ItemKey,
        ReviewItemView Item);

    private sealed record GlossaryCandidate(
        DateTimeOffset DueAt,
        string ItemKey,
        ReviewItemView Item);

    private sealed record ExplainBackCandidate(
        Guid LessonId,
        Guid WorkspaceId,
        string Title,
        string PromptId,
        DateTimeOffset AttemptAt,
        StudyExplainBackPromptView Prompt);

    private sealed record ExplainBackItemCandidate(
        DateTimeOffset DueAt,
        string LessonSortKey,
        string PromptId,
        ReviewItemView Item);

    private sealed record CodingAttemptCandidate(
        DateTimeOffset DueAt,
        string ProfileKey,
        string ChallengeKey,
        ReviewItemView Item);

    private sealed record PracticeDrillCandidate(
        DateTimeOffset DueAt,
        Guid DrillId,
        ReviewItemView Item);
}
