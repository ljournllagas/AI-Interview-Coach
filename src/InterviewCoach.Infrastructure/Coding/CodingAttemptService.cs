using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Coding;

public sealed class CodingAttemptService(
    AppDbContext db,
    ICodeExecutionRunner runner,
    IGenerativeAIProvider ai,
    SettingsService settings,
    ScoreEventWriter scoreEvents,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<CodingAttemptView>> SubmitAsync(
        CodingAttemptInput input,
        CancellationToken ct)
    {
        var challengeKey = input.ChallengeKey?.Trim();
        if (string.IsNullOrEmpty(challengeKey))
        {
            return Invalid<CodingAttemptView>("challengeKey", "Choose a coding challenge.");
        }

        var entry = CodingChallengeCatalog.Find(challengeKey);
        if (entry is null)
        {
            return Failed<CodingAttemptView>(CodingAttemptErrors.ChallengeNotFound);
        }

        var code = input.Code?.Trim() ?? string.Empty;
        if (code.Length == 0 || code.Length > 20_000)
        {
            return Invalid<CodingAttemptView>("code", "Write between 1 and 20,000 characters.");
        }

        CodeExecutionResult result;
        try
        {
            result = await runner.RunAsync(
                new CodeExecutionRequest(entry.Challenge.Key, code),
                ct);
        }
        catch (CodeRunnerUnavailableException)
        {
            return Failed<CodingAttemptView>(CodingAttemptErrors.RunnerUnavailable);
        }

        var status = CodingStatus.ToWire(result.Status);
        var storedResult = JsonSerializer.Serialize(
            new
            {
                status,
                passedTests = result.PassedTests,
                totalTests = result.TotalTests,
                tests = result.Tests,
                compileError = result.CompileError,
                runtimeError = result.RuntimeError,
                timedOut = result.TimedOut,
                examples = result.Examples,
            },
            JsonOptions);
        var attempt = new CodingAttempt
        {
            Id = Guid.NewGuid(),
            ChallengeKey = entry.Challenge.Key,
            Language = entry.Challenge.Language,
            CareerProfileKey = entry.Challenge.CareerProfileKey,
            Code = code,
            Status = status,
            PassedTests = result.PassedTests,
            TotalTests = result.TotalTests,
            Result = storedResult,
        };
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await ScoreEventWriter.LockAsync(db, db.RequireUserId(), ct);
            // Read after the lock, so that a view that delete data added is older than this pass.
            attempt.CreatedAt = clock.GetUtcNow();
            db.CodingAttempts.Add(attempt);
            await db.SaveChangesAsync(ct);
            // Only a pass that earns points completes a Rival Challenge (R39a).
            if (PassedAllTests(attempt)
                && !await SolutionOpenedBeforeAsync(attempt, ct)
                && await scoreEvents.TryRecordAsync(
                    transaction,
                    new ScoreEvent
                    {
                        CareerProfileKey = attempt.CareerProfileKey,
                        Source = ScoreSources.CodingPass,
                        SourceKey = attempt.ChallengeKey,
                        Points = LeaderboardRules.CodingPassPoints,
                        WeekStart = LeaderboardRules.WeekStart(attempt.CreatedAt),
                        EarnedAt = attempt.CreatedAt,
                    },
                    ct))
            {
                await scoreEvents.CompleteRivalChallengesAsync(transaction, attempt, ct);
            }

            await transaction.CommitAsync(ct);
        }

        return Ok(await ViewAsync(attempt, ct));
    }

    public async Task<DocumentOutcome<CodingAttemptView>> ReadAsync(Guid id, CancellationToken ct)
    {
        var attempt = await db.CodingAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        return attempt is null
            ? Failed<CodingAttemptView>(CodingAttemptErrors.NotFound)
            : Ok(await ViewAsync(attempt, ct));
    }

    public async Task<DocumentOutcome<IReadOnlyList<CodingAttemptHistoryView>>> ReadHistoryAsync(
        string? challengeKey,
        CancellationToken ct)
    {
        var key = challengeKey?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return Invalid<IReadOnlyList<CodingAttemptHistoryView>>("challengeKey", "Choose a coding challenge.");
        }

        var entry = CodingChallengeCatalog.Find(key);
        if (entry is null)
        {
            return Failed<IReadOnlyList<CodingAttemptHistoryView>>(CodingAttemptErrors.ChallengeNotFound);
        }

        var rows = await db.CodingAttempts
            .AsNoTracking()
            .Where(row => row.ChallengeKey == entry.Challenge.Key
                && row.CareerProfileKey == entry.Challenge.CareerProfileKey)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(10)
            .ToListAsync(ct);

        var views = new List<CodingAttemptHistoryView>(rows.Count);
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var previousRow = rows.Count < 2 ? null : index == 0 ? rows[1] : rows[0];
            var result = ParseStoredResult(row.Result);
            views.Add(new CodingAttemptHistoryView(
                row.Id,
                row.ChallengeKey,
                entry.Challenge.Title,
                row.Language,
                row.CareerProfileKey,
                row.Status,
                row.PassedTests,
                row.TotalTests,
                result?.Tests ?? [],
                result?.CompileError,
                result?.RuntimeError,
                result?.TimedOut ?? false,
                result?.Examples ?? [],
                row.CreatedAt,
                previousRow is null ? null : PreviousView(previousRow),
                ParseFeedback(row),
                row.Code.Trim(),
                row.Rating,
                row.RatedAt));
        }

        return Ok<IReadOnlyList<CodingAttemptHistoryView>>(views);
    }

    public async Task<DocumentOutcome<CodingRatingView>> RateAsync(
        Guid id,
        CodingRatingInput? input,
        CancellationToken ct)
    {
        var rating = input?.Rating?.Trim();
        if (!CodingAttemptRatings.IsValid(rating))
        {
            return Invalid<CodingRatingView>("rating", "Choose a rating.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The submission lock: no newer attempt lands between the latest check and the save.
        await ScoreEventWriter.LockAsync(db, db.RequireUserId(), ct);
        var attempt = await db.CodingAttempts.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (attempt is null)
        {
            return Failed<CodingRatingView>(CodingAttemptErrors.NotFound);
        }

        var latestId = await db.CodingAttempts
            .Where(row => row.CareerProfileKey == attempt.CareerProfileKey
                && row.ChallengeKey == attempt.ChallengeKey)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => row.Id)
            .FirstAsync(ct);
        if (latestId != attempt.Id || !PassedAllTests(attempt))
        {
            return Failed<CodingRatingView>(CodingAttemptErrors.NotRatable);
        }

        var now = clock.GetUtcNow();
        var itemKey = ReviewQueueRules.CodingAttemptKey(attempt.CareerProfileKey, attempt.ChallengeKey);
        var completion = await db.ReviewCompletions.FirstOrDefaultAsync(
            row => row.Source == ReviewQueueRules.SourceCodingAttempt && row.ItemKey == itemKey,
            ct);
        var schedule = ReviewQueueRules.ScheduleCodingRating(
            rating == CodingAttemptRatings.GotIt,
            now,
            completion?.NextReviewAt,
            completion?.Step ?? 0);
        if (completion is null)
        {
            completion = new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = ReviewQueueRules.SourceCodingAttempt,
                ItemKey = itemKey,
            };
            db.ReviewCompletions.Add(completion);
        }

        completion.CompletedAt = now;
        completion.NextReviewAt = schedule.DueAt;
        completion.Step = schedule.Step;
        attempt.Rating = rating;
        attempt.RatedAt = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new CodingRatingView(attempt.Id, rating!, now, schedule.DueAt));
    }

    public async Task<IReadOnlyList<CodingResultView>> ReadResultsAsync(CancellationToken ct)
    {
        var rows = await db.CodingAttempts
            .AsNoTracking()
            .Where(attempt => attempt.Id == db.CodingAttempts
                .Where(other => other.CareerProfileKey == attempt.CareerProfileKey
                    && other.ChallengeKey == attempt.ChallengeKey)
                .OrderByDescending(other => other.CreatedAt)
                .ThenByDescending(other => other.Id)
                .Select(other => other.Id)
                .FirstOrDefault())
            .Select(attempt => new CodingAttempt
            {
                CareerProfileKey = attempt.CareerProfileKey,
                ChallengeKey = attempt.ChallengeKey,
                Status = attempt.Status,
                PassedTests = attempt.PassedTests,
                TotalTests = attempt.TotalTests,
                Rating = attempt.Rating,
                RatedAt = attempt.RatedAt,
                CreatedAt = attempt.CreatedAt,
            })
            .ToListAsync(ct);

        var results = new List<CodingResultView>();
        foreach (var row in rows
                     .OrderBy(row => row.CareerProfileKey, StringComparer.Ordinal)
                     .ThenBy(row => row.ChallengeKey, StringComparer.Ordinal))
        {
            var challenge = CodingChallengeCatalog.Find(row.ChallengeKey)?.Challenge;
            if (challenge is null || challenge.CareerProfileKey != row.CareerProfileKey)
            {
                continue;
            }

            var (rating, updatedAt) = !PassedAllTests(row)
                ? (CodingAttemptRatings.NeedsPractice, row.CreatedAt)
                : row is { Rating: { } chosen, RatedAt: { } ratedAt }
                    ? (chosen, ratedAt)
                    : (CodingAttemptRatings.GotIt, row.CreatedAt);
            results.AddRange(challenge.CompetencyKeys.Select(competency => new CodingResultView(
                row.CareerProfileKey,
                row.ChallengeKey,
                competency,
                rating,
                updatedAt)));
        }

        return results;
    }

    public async Task<DocumentOutcome<CodingSolutionView>> ReadSolutionAsync(
        string? challengeKey,
        CancellationToken ct)
    {
        var key = challengeKey?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return Failed<CodingSolutionView>(CodingAttemptErrors.ChallengeNotFound);
        }

        var entry = CodingChallengeCatalog.Find(key);
        if (entry is null)
        {
            return Failed<CodingSolutionView>(CodingAttemptErrors.ChallengeNotFound);
        }

        var hasAttempt = await db.CodingAttempts
            .AsNoTracking()
            .AnyAsync(
                row => row.ChallengeKey == entry.Challenge.Key
                    && row.CareerProfileKey == entry.Challenge.CareerProfileKey,
                ct);
        if (!hasAttempt)
        {
            return Failed<CodingSolutionView>(CodingAttemptErrors.SolutionLocked);
        }

        var hasPassed = await db.CodingAttempts
            .AsNoTracking()
            .AnyAsync(
                row => row.ChallengeKey == entry.Challenge.Key
                    && row.CareerProfileKey == entry.Challenge.CareerProfileKey
                    && row.Status == CodingStatus.ToWire(CodeExecutionStatus.Passed)
                    && row.PassedTests == row.TotalTests,
                ct);
        if (!hasPassed)
        {
            // The first open is kept: a later pass of this challenge earns no points (R5).
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO coding_solution_views (user_id, career_profile_key, challenge_key, first_viewed_at)
                VALUES ({db.RequireUserId()}, {entry.Challenge.CareerProfileKey}, {entry.Challenge.Key}, {clock.GetUtcNow()})
                ON CONFLICT DO NOTHING
                """,
                ct);
        }

        var learning = CodingLearningCatalog.Get(entry.Challenge.Key);
        return Ok(new CodingSolutionView(
            entry.Challenge.Key,
            entry.Challenge.Language,
            entry.Harness.ReferenceSolution,
            learning.Explanation,
            learning.TimeComplexity,
            learning.SpaceComplexity));
    }

    public async Task<DocumentOutcome<CodingFeedbackView>> AddFeedbackAsync(
        Guid id,
        Guid? prepBriefId,
        CancellationToken ct)
    {
        var attempt = await db.CodingAttempts
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        if (attempt is null)
        {
            return Failed<CodingFeedbackView>(CodingAttemptErrors.NotFound);
        }

        CodingReviewJobContext? jobContext = null;
        if (prepBriefId is { } briefId)
        {
            var brief = await db.PrepBriefs
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == briefId, ct);
            if (brief is null)
            {
                return Failed<CodingFeedbackView>(PrepBriefErrors.NotFound);
            }

            var briefProfileKey = await db.CareerProfiles
                .AsNoTracking()
                .Where(row => row.Id == brief.CareerProfileId)
                .Select(row => row.ProfileKey)
                .FirstOrDefaultAsync(ct);
            if (!string.Equals(briefProfileKey, attempt.CareerProfileKey, StringComparison.Ordinal))
            {
                return Failed<CodingFeedbackView>(PrepBriefErrors.NotFound);
            }

            var version = await db.JobDescriptionVersions
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == brief.JobDescriptionVersionId, ct);
            var job = version is null
                ? null
                : await db.JobDescriptions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(row => row.Id == version.JobDescriptionId, ct);
            var resume = brief.ResumeVersionId is { } resumeVersionId
                ? await db.ResumeVersions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(row => row.Id == resumeVersionId, ct)
                : null;

            jobContext = new CodingReviewJobContext(
                job?.Title?.Trim() ?? string.Empty,
                job?.Company?.Trim() ?? string.Empty,
                version?.RawText,
                version?.Analysis,
                resume?.ExtractedText,
                resume?.Analysis,
                BuildPrepBriefFocus(brief.Content));
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<CodingFeedbackView>(InterviewErrors.ConsentRequired);
        }

        var challenge = CodingChallengeCatalog.Find(attempt.ChallengeKey);
        var stored = ParseStoredResult(attempt.Result);
        var input = new CodingReviewPromptInput(
            attempt.ChallengeKey,
            challenge?.Challenge.Title ?? attempt.ChallengeKey,
            challenge?.Challenge.Description ?? string.Empty,
            attempt.Language,
            challenge?.Challenge.EntryPoint ?? string.Empty,
            attempt.Status,
            attempt.PassedTests,
            attempt.TotalTests,
            stored?.TimedOut ?? false,
            (stored?.Tests ?? []).Select(test => new CodingReviewTestInput(test.Name, test.Passed, test.Message)).ToList(),
            stored?.CompileError,
            stored?.RuntimeError,
            attempt.Code,
            jobContext);
        CodingReviewModel model;
        string modelId;
        try
        {
            var result = await ai.GenerateStructuredAsync<CodingReviewModel>(
                new StructuredRequest(
                    CodingReviewPrompts.OperationId(attempt.Id),
                    TaskAliases.TextReasoning,
                    CodingReviewPrompts.SystemInstruction,
                    CodingReviewPrompts.UserContent(input),
                    CodingReviewPrompts.SchemaJson,
                    InterviewId: null),
                ct);
            model = result.Value;
            modelId = result.ModelId;
        }
        catch (AiException error)
        {
            return new DocumentOutcome<CodingFeedbackView>.AiFailed(error);
        }

        var content = CodingReviewValidation.Normalize(model);
        if (content is null)
        {
            return Failed<CodingFeedbackView>(EvaluationErrors.AiOutputInvalid);
        }

        var now = clock.GetUtcNow();
        attempt.Feedback = JsonSerializer.Serialize(content, JsonOptions);
        attempt.FeedbackPromptVersion = CodingReviewPrompts.PromptVersion;
        attempt.FeedbackModelId = modelId;
        attempt.FeedbackAt = now;
        await db.SaveChangesAsync(ct);
        return Ok(new CodingFeedbackView(
            content.Summary,
            content.RootCause,
            content.Suggestions,
            content.NextSteps,
            attempt.FeedbackPromptVersion,
            attempt.FeedbackModelId,
            now));
    }

    private async Task<CodingAttemptView> ViewAsync(CodingAttempt attempt, CancellationToken ct)
    {
        var previous = await db.CodingAttempts
            .AsNoTracking()
            .Where(row => row.CareerProfileKey == attempt.CareerProfileKey
                && row.ChallengeKey == attempt.ChallengeKey
                && row.Id != attempt.Id)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(ct);
        var previousView = previous is null ? null : PreviousView(previous);
        var title = CodingChallengeCatalog.Find(attempt.ChallengeKey)?.Challenge.Title ?? attempt.ChallengeKey;
        var result = ParseStoredResult(attempt.Result);
        return new CodingAttemptView(
            attempt.Id,
            attempt.ChallengeKey,
            title,
            attempt.Language,
            attempt.CareerProfileKey,
            attempt.Status,
            attempt.PassedTests,
            attempt.TotalTests,
            result?.Tests ?? [],
            result?.CompileError,
            result?.RuntimeError,
            result?.TimedOut ?? false,
            result?.Examples ?? [],
            attempt.CreatedAt,
            previousView,
            ParseFeedback(attempt),
            await SignalPointsAsync(attempt, ct),
            attempt.Rating,
            attempt.RatedAt);
    }

    private static bool PassedAllTests(CodingAttempt attempt) =>
        attempt.Status == CodingStatus.ToWire(CodeExecutionStatus.Passed) && attempt.PassedTests == attempt.TotalTests;

    private Task<bool> SolutionOpenedBeforeAsync(CodingAttempt attempt, CancellationToken ct) =>
        db.CodingSolutionOpens.AnyAsync(
            row => row.CareerProfileKey == attempt.CareerProfileKey
                && row.ChallengeKey == attempt.ChallengeKey
                && row.FirstViewedAt <= attempt.CreatedAt,
            ct);

    // The times are compared in the database, because Postgres keeps microseconds.
    private async Task<SignalPointsView?> SignalPointsAsync(CodingAttempt attempt, CancellationToken ct)
    {
        if (!PassedAllTests(attempt))
        {
            return null;
        }

        var events = db.ScoreEvents
            .AsNoTracking()
            .Where(row => row.CareerProfileKey == attempt.CareerProfileKey);
        var forChallenge = events
            .Where(row => row.Source == ScoreSources.CodingPass && row.SourceKey == attempt.ChallengeKey);
        var earnedId = await forChallenge
            .Where(row => row.EarnedAt == attempt.CreatedAt)
            .Select(row => (Guid?)row.Id)
            .FirstOrDefaultAsync(ct);
        if (earnedId is { } id)
        {
            var facts = await events
                .Select(row => new ScoreFact(row.Id, row.Source, row.TargetLevel, row.Points, row.WeekStart, row.EarnedAt))
                .ToListAsync(ct);
            return new SignalPointsView(LeaderboardRules.CodingPassPoints, null, LeaderboardRules.TierReached(facts, id));
        }

        if (await SolutionOpenedBeforeAsync(attempt, ct))
        {
            return new SignalPointsView(0, "solution_opened", null);
        }

        return await forChallenge.AnyAsync(ct) ? new SignalPointsView(0, "already_earned", null) : null;
    }

    private static string BuildPrepBriefFocus(string? contentJson)
    {
        if (string.IsNullOrWhiteSpace(contentJson))
        {
            return string.Empty;
        }

        try
        {
            var content = JsonSerializer.Deserialize<StoredPrepBriefContent>(contentJson, JsonOptions);
            if (content is null)
            {
                return string.Empty;
            }

            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(content.Summary))
            {
                lines.Add($"Summary: {content.Summary}");
            }

            var gapCount = 0;
            foreach (var gap in content.Gaps ?? [])
            {
                if (gap is null) continue;
                lines.Add($"Gap: {gap.Title ?? string.Empty} ({gap.Priority ?? string.Empty}): {gap.Action ?? string.Empty}");
                if (++gapCount == 5) break;
            }

            var requirementCount = 0;
            foreach (var requirement in content.Requirements ?? [])
            {
                if (requirement is null) continue;
                lines.Add(
                    $"Requirement: {requirement.Requirement ?? string.Empty} ({requirement.Status ?? string.Empty}): {requirement.Action ?? string.Empty}");
                if (++requirementCount == 5) break;
            }

            return string.Join('\n', lines);
        }
        catch (JsonException)
        {
            return string.Empty;
        }
        catch (NotSupportedException)
        {
            return string.Empty;
        }
    }

    private static CodingAttemptPreviousView PreviousView(CodingAttempt attempt) =>
        new(
            attempt.Id,
            attempt.Status,
            attempt.PassedTests,
            attempt.TotalTests,
            attempt.CreatedAt);

    private static CodingFeedbackView? ParseFeedback(CodingAttempt attempt)
    {
        if (string.IsNullOrWhiteSpace(attempt.Feedback)
            || attempt.FeedbackAt is not { } feedbackAt
            || string.IsNullOrWhiteSpace(attempt.FeedbackPromptVersion)
            || string.IsNullOrWhiteSpace(attempt.FeedbackModelId))
        {
            return null;
        }

        try
        {
            var content = JsonSerializer.Deserialize<CodingReviewContent>(attempt.Feedback, JsonOptions);
            if (content is not null
                && !string.IsNullOrWhiteSpace(content.Summary)
                && content.RootCause is not null)
            {
                return new CodingFeedbackView(
                    content.Summary,
                    content.RootCause,
                    content.Suggestions ?? [],
                    content.NextSteps ?? [],
                    attempt.FeedbackPromptVersion,
                    attempt.FeedbackModelId,
                    feedbackAt);
            }
        }
        catch (JsonException)
        {
            // Malformed stored feedback is treated as absent.
        }

        return null;
    }

    private static StoredResult? ParseStoredResult(string? resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<StoredResult>(resultJson, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private sealed record StoredResult(
        string? Status,
        int PassedTests,
        int TotalTests,
        IReadOnlyList<CodeTestResult>? Tests,
        string? CompileError,
        string? RuntimeError,
        bool TimedOut,
        IReadOnlyList<CodeExampleResult>? Examples);

    private sealed record StoredPrepBriefContent(
        string? Summary,
        IReadOnlyList<StoredPrepRequirement?>? Requirements,
        IReadOnlyList<StoredPrepGap?>? Gaps);

    private sealed record StoredPrepRequirement(string? Requirement, string? Status, string? Action);

    private sealed record StoredPrepGap(string? Title, string? Priority, string? Action);
}
