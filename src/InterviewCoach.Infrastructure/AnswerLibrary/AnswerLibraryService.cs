using System.Text.Json;
using InterviewCoach.Application.AnswerCoach;
using InterviewCoach.Application.AnswerLibrary;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.PrepBank;
using InterviewCoach.Infrastructure.AnswerCoach;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Progress;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.AnswerLibrary;

public sealed class AnswerLibraryService(
    AppDbContext db,
    PrepBankQueries prepBanks,
    AnswerCoachService answerCoach)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AnswerLibraryView> ReadAsync(CancellationToken ct)
    {
        var profiles = new Dictionary<string, ProgressProfileContext?>(StringComparer.Ordinal);
        var banks = new Dictionary<string, PrepBankView?>(StringComparer.Ordinal);
        var competencies = new Dictionary<(Guid VersionId, string CompetencyKey), string>();
        var interviewProfiles = new Dictionary<Guid, string?>();
        var careerProfiles = new Dictionary<Guid, string?>();
        var briefJobs = new Dictionary<Guid, Guid?>();
        var turnAnswers = new Dictionary<Guid, string?>();

        async Task<ProgressProfileContext?> ProfileAsync(string key)
        {
            if (!profiles.TryGetValue(key, out var context))
            {
                context = await ProgressProfileContext.LoadAsync(db, key, ct);
                profiles[key] = context;
            }

            return context;
        }

        async Task<PrepBankView?> BankAsync(string key)
        {
            if (!banks.TryGetValue(key, out var bank))
            {
                bank = await prepBanks.GetAsync(key, ct);
                banks[key] = bank;
            }

            return bank;
        }

        async Task<string> CompetencyAsync(Guid versionId, string competencyKey)
        {
            if (competencies.TryGetValue((versionId, competencyKey), out var cached))
            {
                return cached;
            }

            var displayName = await (
                from profileCompetency in db.ProfileCompetencies.AsNoTracking()
                join competency in db.CareerCompetencies.AsNoTracking()
                    on profileCompetency.CompetencyId equals competency.Id
                where profileCompetency.CareerProfileVersionId == versionId
                    && competency.CompetencyKey == competencyKey
                select competency.DisplayName).FirstOrDefaultAsync(ct);
            var resolved = string.IsNullOrWhiteSpace(displayName)
                ? BehavioralThemes.DisplayName(competencyKey) ?? competencyKey
                : displayName;
            competencies[(versionId, competencyKey)] = resolved;
            return resolved;
        }

        async Task<string?> InterviewProfileKeyAsync(Guid interviewId)
        {
            if (!interviewProfiles.TryGetValue(interviewId, out var key))
            {
                key = await db.Interviews.AsNoTracking()
                    .Where(row => row.Id == interviewId)
                    .Select(row => row.CareerProfileKey)
                    .FirstOrDefaultAsync(ct);
                interviewProfiles[interviewId] = key;
            }

            return key;
        }

        async Task<string> CareerProfileKeyAsync(Guid profileId)
        {
            if (!careerProfiles.TryGetValue(profileId, out var key))
            {
                key = await db.CareerProfiles.AsNoTracking()
                    .Where(row => row.Id == profileId)
                    .Select(row => row.ProfileKey)
                    .FirstOrDefaultAsync(ct);
                careerProfiles[profileId] = key;
            }

            return key ?? string.Empty;
        }

        async Task<Guid?> BriefJobDescriptionIdAsync(Guid briefId)
        {
            if (!briefJobs.TryGetValue(briefId, out var jobDescriptionId))
            {
                jobDescriptionId = await (
                    from brief in db.PrepBriefs.AsNoTracking()
                    join version in db.JobDescriptionVersions.AsNoTracking()
                        on brief.JobDescriptionVersionId equals version.Id
                    where brief.Id == briefId
                    select (Guid?)version.JobDescriptionId).FirstOrDefaultAsync(ct);
                briefJobs[briefId] = jobDescriptionId;
            }

            return jobDescriptionId;
        }

        string DisplayName(ProgressProfileContext? context, string fallback) =>
            string.IsNullOrWhiteSpace(context?.DisplayName) ? fallback : context.DisplayName;

        var prepBank = await ReadPrepBankAsync();
        var practiceDrills = await ReadPracticeDrillsAsync();
        var interviewAnswers = await ReadInterviewAnswersAsync();
        var codingAttempts = await ReadCodingAttemptsAsync();
        var answerCoachItems = await ReadAnswerCoachAsync();

        var total = prepBank.Count
            + practiceDrills.Count
            + interviewAnswers.Count
            + codingAttempts.Count
            + answerCoachItems.Count;

        return new AnswerLibraryView(
            new AnswerLibraryCounts(
                prepBank.Count,
                practiceDrills.Count,
                interviewAnswers.Count,
                codingAttempts.Count,
                answerCoachItems.Count,
                total),
            prepBank.Items,
            practiceDrills.Items,
            interviewAnswers.Items,
            codingAttempts.Items,
            answerCoachItems.Items);

        async Task<(int Count, List<AnswerLibraryPrepBankItemView> Items)> ReadPrepBankAsync()
        {
            var rows = await db.PrepBankProgress.AsNoTracking().ToListAsync(ct);
            var items = new List<AnswerLibraryPrepBankItemView>();
            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.AnswerDraft) && row.Rating is null && !row.Saved)
                {
                    continue;
                }

                var context = await ProfileAsync(row.ProfileKey);
                var bank = await BankAsync(row.ProfileKey);
                if (context is null
                    || bank is null
                    || row.ProfileVersion != bank.ProfileVersion
                    || context.VersionNumber != bank.ProfileVersion)
                {
                    continue;
                }

                var item = bank.Items.FirstOrDefault(
                    candidate => string.Equals(candidate.Id, row.QuestionId, StringComparison.Ordinal));
                if (item is null)
                {
                    continue;
                }

                var competencyDisplayName = string.IsNullOrWhiteSpace(item.CompetencyDisplayName)
                    ? item.CompetencyKey
                    : item.CompetencyDisplayName;
                items.Add(new AnswerLibraryPrepBankItemView(
                    row.ProfileKey,
                    DisplayName(context, row.ProfileKey),
                    item.CompetencyKey,
                    competencyDisplayName,
                    row.QuestionId,
                    AnswerLibraryRules.ClipTitle(item.Question),
                    AnswerLibraryRules.ClipPreview(row.AnswerDraft),
                    row.Rating,
                    row.Saved,
                    row.UpdatedAt,
                    $"/drills?profile={Uri.EscapeDataString(row.ProfileKey)}&competency={Uri.EscapeDataString(item.CompetencyKey)}&question={Uri.EscapeDataString(row.QuestionId)}#prep-bank"));
            }

            var ordered = items
                .OrderByDescending(row => row.UpdatedAt)
                .ThenBy(row => row.ProfileKey, StringComparer.Ordinal)
                .ThenBy(row => row.QuestionId, StringComparer.Ordinal)
                .ToList();
            return (ordered.Count, ordered.Take(AnswerLibraryRules.MaxItemsPerSource).ToList());
        }

        async Task<(int Count, List<AnswerLibraryPracticeDrillItemView> Items)> ReadPracticeDrillsAsync()
        {
            var candidates = await db.PracticeDrills.AsNoTracking()
                .Where(row => (row.Status == "answered" || row.Status == "evaluated")
                    && row.Answer != null
                    && row.Answer != "")
                .Select(row => new
                {
                    row.Id,
                    row.SourceInterviewId,
                    row.SourceTurnId,
                    row.SourcePrepBriefId,
                    row.SourceJobInterviewQuestionId,
                    row.CareerProfileId,
                    row.CareerProfileVersionId,
                    row.Question,
                    row.CompetencyKey,
                    row.Answer,
                    row.Status,
                    row.UpdatedAt,
                })
                .ToListAsync(ct);
            var qualifyingRows = candidates
                .Where(row => !string.IsNullOrWhiteSpace(row.Answer))
                .ToList();
            if (qualifyingRows.Count == 0)
            {
                return (0, []);
            }

            var qualifying = qualifyingRows
                .OrderByDescending(row => row.UpdatedAt)
                .ThenByDescending(row => row.Id)
                .Take(AnswerLibraryRules.MaxItemsPerSource)
                .ToList();

            var selectedIds = qualifying.Select(row => row.Id).ToList();
            var evaluations = await db.PracticeDrills.AsNoTracking()
                .Where(row => selectedIds.Contains(row.Id))
                .Select(row => new { row.Id, row.Evaluation })
                .ToDictionaryAsync(row => row.Id, row => row.Evaluation, ct);

            var turnIds = qualifying
                .Where(row => row.SourcePrepBriefId is null
                    && row.Status == "evaluated"
                    && row.SourceTurnId is not null)
                .Select(row => row.SourceTurnId!.Value)
                .Distinct()
                .ToList();
            if (turnIds.Count > 0)
            {
                var turns = await db.InterviewTurns.AsNoTracking()
                    .Where(row => turnIds.Contains(row.Id))
                    .Select(row => new { row.Id, row.Answer })
                    .ToListAsync(ct);
                foreach (var turn in turns)
                {
                    turnAnswers[turn.Id] = turn.Answer;
                }
            }

            var questionIds = qualifying
                .Where(row => row.SourceJobInterviewQuestionId is not null)
                .Select(row => row.SourceJobInterviewQuestionId!.Value)
                .ToList();
            var jobInterviewIds = await db.JobInterviewQuestions.AsNoTracking()
                .Where(row => questionIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.JobInterviewId, ct);

            var items = new List<AnswerLibraryPracticeDrillItemView>(qualifying.Count);
            foreach (var row in qualifying)
            {
                var sourceKind = row.SourceJobInterviewQuestionId is not null ? RealQuestionDrills.SourceKind
                    : row.SourcePrepBriefId is null ? "interview" : "prep_brief";
                var profileKey = sourceKind == "interview" && row.SourceInterviewId is { } sourceInterviewId
                    ? await InterviewProfileKeyAsync(sourceInterviewId)
                    : null;
                if (string.IsNullOrWhiteSpace(profileKey))
                {
                    profileKey = await CareerProfileKeyAsync(row.CareerProfileId);
                }

                var context = await ProfileAsync(profileKey);
                var competencyDisplayName =
                    (sourceKind == RealQuestionDrills.SourceKind ? RealQuestionDrills.KeyName(row.CompetencyKey) : null)
                    ?? (string.Equals(row.CompetencyKey, "prep-brief", StringComparison.Ordinal)
                        ? "Prep brief question"
                        : await CompetencyAsync(row.CareerProfileVersionId, row.CompetencyKey));

                string? originalAnswer = null;
                if (sourceKind == "interview"
                    && row.Status == "evaluated"
                    && row.SourceTurnId is { } sourceTurnId
                    && turnAnswers.TryGetValue(sourceTurnId, out var sourceAnswer)
                    && !string.IsNullOrWhiteSpace(sourceAnswer))
                {
                    originalAnswer = AnswerLibraryRules.ClipPreview(sourceAnswer);
                }

                string? improvedAnswer = null;
                if (row.Status == "evaluated"
                    && evaluations.TryGetValue(row.Id, out var evaluationJson)
                    && !string.IsNullOrWhiteSpace(evaluationJson))
                {
                    try
                    {
                        var evaluation = JsonSerializer.Deserialize<PracticeDrillEvaluationView>(
                            evaluationJson,
                            JsonOptions);
                        if (evaluation is not null && !string.IsNullOrWhiteSpace(evaluation.ImprovedAnswer))
                        {
                            improvedAnswer = AnswerLibraryRules.ClipPreview(evaluation.ImprovedAnswer);
                        }
                    }
                    catch (JsonException)
                    {
                        // Malformed stored evaluations degrade to no stronger-answer preview.
                    }
                    catch (NotSupportedException)
                    {
                        // Unsupported stored shapes degrade to no stronger-answer preview.
                    }
                }

                string? sourceDeepLink = null;
                if (sourceKind == "interview" && row.SourceInterviewId is { } interviewId)
                {
                    sourceDeepLink = $"/interviews/{interviewId:D}#report-questions";
                }
                else if (sourceKind == "prep_brief"
                    && row.SourcePrepBriefId is { } briefId
                    && await BriefJobDescriptionIdAsync(briefId) is { } jobDescriptionId)
                {
                    sourceDeepLink = $"/job-descriptions/{jobDescriptionId:D}#prep-brief";
                }

                else if (row.SourceJobInterviewQuestionId is { } questionId
                    && jobInterviewIds.TryGetValue(questionId, out var jobInterviewId))
                {
                    sourceDeepLink = $"/job-interviews/{jobInterviewId:D}/record";
                }

                items.Add(new AnswerLibraryPracticeDrillItemView(
                    row.Id,
                    sourceKind,
                    row.SourceInterviewId,
                    row.SourcePrepBriefId,
                    profileKey,
                    DisplayName(context, profileKey),
                    row.CompetencyKey,
                    competencyDisplayName,
                    AnswerLibraryRules.ClipTitle(row.Question),
                    AnswerLibraryRules.ClipPreview(row.Answer),
                    originalAnswer,
                    improvedAnswer,
                    row.Status,
                    row.UpdatedAt,
                    $"/practice/{row.Id:D}",
                    sourceDeepLink));
            }

            return (qualifyingRows.Count, items);
        }

        async Task<(int Count, List<AnswerLibraryInterviewAnswerView> Items)> ReadInterviewAnswersAsync()
        {
            var rows = await (
                from turn in db.InterviewTurns.AsNoTracking()
                join interview in db.Interviews.AsNoTracking()
                    on turn.InterviewId equals interview.Id
                where turn.Answer != null && turn.Answer != ""
                select new
                {
                    turn.Id,
                    turn.InterviewId,
                    turn.Sequence,
                    turn.Question,
                    turn.Answer,
                    turn.CompetencyKey,
                    turn.AnsweredAt,
                    turn.CreatedAt,
                    interview.Status,
                    interview.CareerProfileKey,
                    interview.CareerProfileVersionId,
                }).ToListAsync(ct);

            var qualifyingRows = rows
                .Where(row => !string.IsNullOrWhiteSpace(row.Answer))
                .ToList();
            var qualifying = qualifyingRows
                .OrderByDescending(row => row.AnsweredAt ?? row.CreatedAt)
                .ThenBy(row => row.InterviewId)
                .ThenBy(row => row.Sequence)
                .ThenBy(row => row.Id)
                .Take(AnswerLibraryRules.MaxItemsPerSource)
                .ToList();

            var items = new List<AnswerLibraryInterviewAnswerView>(qualifying.Count);
            foreach (var row in qualifying)
            {
                var context = await ProfileAsync(row.CareerProfileKey);
                var competencyDisplayName = await CompetencyAsync(row.CareerProfileVersionId, row.CompetencyKey);
                var answeredAt = row.AnsweredAt ?? row.CreatedAt;
                var deepLink = row.Status == "ended"
                    ? $"/interviews/{row.InterviewId:D}#review-{row.Id:D}"
                    : $"/interviews/{row.InterviewId:D}";
                items.Add(new AnswerLibraryInterviewAnswerView(
                    row.InterviewId,
                    row.Id,
                    row.Sequence,
                    row.Status,
                    row.CareerProfileKey,
                    DisplayName(context, row.CareerProfileKey),
                    row.CompetencyKey,
                    competencyDisplayName,
                    AnswerLibraryRules.ClipTitle(row.Question),
                    AnswerLibraryRules.ClipPreview(row.Answer),
                    answeredAt,
                    deepLink));
            }

            return (qualifyingRows.Count, items);
        }

        async Task<(int Count, List<AnswerLibraryCodingAttemptView> Items)> ReadCodingAttemptsAsync()
        {
            var count = await db.CodingAttempts.AsNoTracking().CountAsync(ct);
            var rows = await db.CodingAttempts.AsNoTracking()
                .OrderByDescending(row => row.CreatedAt)
                .ThenByDescending(row => row.Id)
                .Take(AnswerLibraryRules.MaxItemsPerSource)
                .Select(row => new
                {
                    row.Id,
                    row.ChallengeKey,
                    row.Language,
                    row.CareerProfileKey,
                    row.Status,
                    row.PassedTests,
                    row.TotalTests,
                    row.CreatedAt,
                })
                .ToListAsync(ct);

            var items = new List<AnswerLibraryCodingAttemptView>(rows.Count);
            foreach (var row in rows)
            {
                var context = await ProfileAsync(row.CareerProfileKey);
                var title = CodingChallengeCatalog.Find(row.ChallengeKey)?.Challenge.Title ?? row.ChallengeKey;
                items.Add(new AnswerLibraryCodingAttemptView(
                    row.Id,
                    row.ChallengeKey,
                    AnswerLibraryRules.ClipTitle(title),
                    row.Language,
                    row.CareerProfileKey,
                    DisplayName(context, row.CareerProfileKey),
                    row.Status,
                    row.PassedTests,
                    row.TotalTests,
                    row.CreatedAt,
                    $"/coding?challenge={Uri.EscapeDataString(row.ChallengeKey)}#challenge-{Uri.EscapeDataString(row.ChallengeKey)}"));
            }

            return (count, items);
        }

        async Task<(int Count, List<AnswerLibraryAnswerCoachView> Items)> ReadAnswerCoachAsync()
        {
            var outcome = await answerCoach.ListAsync(ct);
            IReadOnlyList<AnswerCoachEvaluationView> views =
                outcome is DocumentOutcome<IReadOnlyList<AnswerCoachEvaluationView>>.Ok ok ? ok.Value : [];
            var items = new List<AnswerLibraryAnswerCoachView>(views.Count);
            foreach (var view in views)
            {
                if (view.Source != AnswerCoachSources.PrepBank && view.Source != AnswerCoachSources.InterviewDrill)
                {
                    continue;
                }

                var context = await ProfileAsync(view.ProfileKey);
                var competencyDisplayName = string.IsNullOrWhiteSpace(view.CompetencyDisplayName)
                    ? view.CompetencyKey
                    : view.CompetencyDisplayName;
                var deepLink = view.Source == AnswerCoachSources.PrepBank
                    ? $"/drills?profile={Uri.EscapeDataString(view.ProfileKey)}&competency={Uri.EscapeDataString(view.CompetencyKey)}&question={Uri.EscapeDataString(view.SourceItemId)}#prep-bank"
                    : $"/drills?profile={Uri.EscapeDataString(view.ProfileKey)}&drill={Uri.EscapeDataString(view.SourceItemId)}";
                items.Add(new AnswerLibraryAnswerCoachView(
                    view.Id,
                    view.Source,
                    view.ProfileKey,
                    DisplayName(context, view.ProfileKey),
                    view.SourceItemId,
                    view.CompetencyKey,
                    competencyDisplayName,
                    AnswerLibraryRules.ClipTitle(view.Question),
                    AnswerLibraryRules.ClipPreview(view.Answer),
                    AnswerLibraryRules.ClipPreview(view.Feedback.ImprovedAnswer),
                    view.EvaluatedAt,
                    deepLink));
            }

            var ordered = items
                .OrderByDescending(row => row.EvaluatedAt)
                .ThenBy(row => row.Source, StringComparer.Ordinal)
                .ThenBy(row => row.ProfileKey, StringComparer.Ordinal)
                .ThenBy(row => row.SourceItemId, StringComparer.Ordinal)
                .ToList();
            return (ordered.Count, ordered.Take(AnswerLibraryRules.MaxItemsPerSource).ToList());
        }
    }
}
