using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.Domain.KnowledgeChecks;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.KnowledgeChecks;

public sealed class KnowledgeCheckService(
    AppDbContext db,
    TimeProvider clock,
    IConfiguration configuration,
    CareerProfileQueries profiles)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<KnowledgeCheckStatusView>> GetStatusAsync(string profileKey, CancellationToken ct)
    {
        if (await profiles.GetAsync(profileKey, ct) is null)
        {
            return Failed<KnowledgeCheckStatusView>(KnowledgeCheckErrors.ProfileNotFound);
        }

        var offered = KnowledgeCheckCatalog.IsOffered(configuration, KnowledgeCheckCatalog.ForProfile(profileKey));
        var created = await db.Certificates.AnyAsync(
            row => row.Kind == Certificate.KnowledgeCheck && row.CareerProfileKey == profileKey, ct);
        var attempts = await ReadAttemptsAsync(profileKey, ct);
        var open = attempts.FirstOrDefault(attempt => attempt.SubmittedAt is null);
        var last = LastSubmitted(attempts);

        var state = created ? "created"
            : attempts.Any(HasPassed) ? "passed"
            : open is not null ? "in_progress"
            : last is not null ? "waiting"
            : "not_started";

        return new DocumentOutcome<KnowledgeCheckStatusView>.Ok(new KnowledgeCheckStatusView(
            offered,
            state,
            open is null ? null : new OpenAttemptSummary(open.Id, ReadAnswers(open).Count),
            last is null
                ? null
                : new SubmittedAttemptSummary(last.Id, last.CorrectCount!.Value, HasPassed(last), last.SubmittedAt!.Value),
            state == "waiting" ? WaitUntil(last!) : null));
    }

    public async Task<DocumentOutcome<KnowledgeCheckStart>> StartAsync(string profileKey, CancellationToken ct)
    {
        var profile = await profiles.GetAsync(profileKey, ct);
        if (profile is null)
        {
            return Failed<KnowledgeCheckStart>(KnowledgeCheckErrors.ProfileNotFound);
        }

        var bank = KnowledgeCheckCatalog.ForProfile(profileKey);
        if (!KnowledgeCheckCatalog.IsOffered(configuration, bank))
        {
            return Failed<KnowledgeCheckStart>(KnowledgeCheckErrors.NotOffered);
        }

        // The lock makes two starts at the same moment give one attempt.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await ScoreEventWriter.LockAsync(db, db.RequireUserId(), ct);

        var attempts = await ReadAttemptsAsync(profileKey, ct);
        var open = attempts.FirstOrDefault(attempt => attempt.SubmittedAt is null);
        if (open is not null)
        {
            return Started(new KnowledgeCheckStart(ToOpenView(open, offered: true), false, null));
        }

        if (attempts.Any(HasPassed))
        {
            return Failed<KnowledgeCheckStart>(KnowledgeCheckErrors.Passed);
        }

        var last = LastSubmitted(attempts);
        if (last is not null && WaitUntil(last) is { } until)
        {
            return Started(new KnowledgeCheckStart(null, false, until));
        }

        var competencies = (await profiles.GetCompetenciesAsync(profileKey, null, ct))!.Competencies
            .Select(item => new PickCompetency(item.Key, item.DisplayName, item.CoverageWeight))
            .ToList();
        var timesSeen = attempts
            .SelectMany(attempt => ReadPaper(attempt).Questions)
            .GroupBy(question => question.Id)
            .ToDictionary(group => group.Key, group => group.Count());
        var paper = new AttemptPaper(
            profile.DisplayName,
            KnowledgeCheckRules.Pick(competencies, bank!.Questions, timesSeen, Random.Shared));
        var created = new KnowledgeCheckAttempt
        {
            Id = Guid.NewGuid(),
            CareerProfileKey = profileKey,
            Questions = JsonSerializer.Serialize(paper, Json),
            StartedAt = clock.GetUtcNow(),
        };
        db.KnowledgeCheckAttempts.Add(created);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Started(new KnowledgeCheckStart(ToOpenView(created, offered: true), true, null));
    }

    public async Task<DocumentOutcome<KnowledgeCheckAttemptView>> GetAsync(Guid id, CancellationToken ct)
    {
        var attempt = await db.KnowledgeCheckAttempts.AsNoTracking().FirstOrDefaultAsync(row => row.Id == id, ct);
        if (attempt is null)
        {
            return Failed<KnowledgeCheckAttemptView>(KnowledgeCheckErrors.NotFound);
        }

        return new DocumentOutcome<KnowledgeCheckAttemptView>.Ok(attempt.SubmittedAt is null
            ? ToOpenView(attempt, IsOffered(attempt))
            : await ToSubmittedViewAsync(attempt, ct));
    }

    public async Task<DocumentOutcome<bool>> SaveAsync(
        Guid id,
        string questionId,
        KnowledgeAnswerInput? input,
        CancellationToken ct)
    {
        // The lock keeps both answers of two saves at the same moment.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await ScoreEventWriter.LockAsync(db, db.RequireUserId(), ct);
        var attempt = await db.KnowledgeCheckAttempts.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (attempt is null)
        {
            return Failed<bool>(KnowledgeCheckErrors.NotFound);
        }

        if (attempt.SubmittedAt is not null)
        {
            return Failed<bool>(KnowledgeCheckErrors.Submitted);
        }

        if (!IsOffered(attempt))
        {
            return Failed<bool>(KnowledgeCheckErrors.NotOffered);
        }

        var question = ReadPaper(attempt).Questions.FirstOrDefault(item => item.Id == questionId);
        if (question is null || input?.Option is not { } option || option < 0 || option >= question.Options.Count)
        {
            return Invalid<bool>("option", "Choose one of the options of a question in this attempt.");
        }

        var answers = ReadAnswers(attempt);
        answers[questionId] = option;
        attempt.Answers = JsonSerializer.Serialize(answers, Json);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new DocumentOutcome<bool>.Ok(true);
    }

    public async Task<DocumentOutcome<KnowledgeCheckAttemptView>> SubmitAsync(
        Guid id,
        KnowledgeSubmitInput? input,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await ScoreEventWriter.LockAsync(db, db.RequireUserId(), ct);
        var attempt = await db.KnowledgeCheckAttempts.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (attempt is null)
        {
            return Failed<KnowledgeCheckAttemptView>(KnowledgeCheckErrors.NotFound);
        }

        // A second submit gives the stored result.
        if (attempt.SubmittedAt is not null)
        {
            return await GetAsync(id, ct);
        }

        if (!IsOffered(attempt))
        {
            return Failed<KnowledgeCheckAttemptView>(KnowledgeCheckErrors.NotOffered);
        }

        var paper = ReadPaper(attempt);
        var answers = ReadSubmitted(paper, input);
        if (answers is null)
        {
            return Invalid<KnowledgeCheckAttemptView>(
                "answers", "Send one listed option for each question of this attempt, and no question twice.");
        }

        if (answers.Count < paper.Questions.Count)
        {
            return Failed<KnowledgeCheckAttemptView>(KnowledgeCheckErrors.Incomplete);
        }

        attempt.Answers = JsonSerializer.Serialize(answers, Json);
        attempt.CorrectCount = KnowledgeCheckRules.Grade(paper, answers).CorrectCount;
        attempt.SubmittedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        // Read again, so that this answer and a later one hold the same stored time.
        return await GetAsync(id, ct);
    }

    // Null when an entry is not an option of one question of the paper, or when a question comes twice.
    private static Dictionary<string, int>? ReadSubmitted(AttemptPaper paper, KnowledgeSubmitInput? input)
    {
        if (input?.Answers is null)
        {
            return null;
        }

        var options = paper.Questions.ToDictionary(question => question.Id, question => question.Options.Count);
        var answers = new Dictionary<string, int>();
        foreach (var entry in input.Answers)
        {
            if (entry is not { QuestionId: { } questionId, Option: { } option }
                || !options.TryGetValue(questionId, out var count)
                || option < 0
                || option >= count
                || !answers.TryAdd(questionId, option))
            {
                return null;
            }
        }

        return answers;
    }

    private bool IsOffered(KnowledgeCheckAttempt attempt) =>
        KnowledgeCheckCatalog.IsOffered(configuration, KnowledgeCheckCatalog.ForProfile(attempt.CareerProfileKey));

    // The result needs no setting: a learner keeps what they did.
    private async Task<KnowledgeCheckAttemptView> ToSubmittedViewAsync(KnowledgeCheckAttempt attempt, CancellationToken ct)
    {
        var paper = ReadPaper(attempt);
        var grade = KnowledgeCheckRules.Grade(paper, ReadAnswers(attempt));
        var latest = (await profiles.GetCompetenciesAsync(attempt.CareerProfileKey, null, ct))?.Competencies
            .Select(competency => competency.Key)
            .ToHashSet() ?? [];
        return new KnowledgeCheckAttemptView(
            attempt.Id,
            attempt.CareerProfileKey,
            paper.ProfileName,
            IsOffered(attempt),
            attempt.SubmittedAt,
            [],
            new Dictionary<string, int>(),
            new KnowledgeCheckResultView(
                grade.CorrectCount,
                paper.Questions.Count,
                grade.Passed,
                grade.Competencies
                    .Select(item => new CompetencyResultView(
                        item.Key, item.Name, item.Correct, item.Total, latest.Contains(item.Key)))
                    .ToList(),
                grade.Wrong));
    }

    private Task<List<KnowledgeCheckAttempt>> ReadAttemptsAsync(string profileKey, CancellationToken ct) =>
        db.KnowledgeCheckAttempts.AsNoTracking().Where(row => row.CareerProfileKey == profileKey).ToListAsync(ct);

    private static KnowledgeCheckAttempt? LastSubmitted(IEnumerable<KnowledgeCheckAttempt> attempts) =>
        attempts.Where(attempt => attempt.SubmittedAt is not null).MaxBy(attempt => attempt.SubmittedAt);

    private static bool HasPassed(KnowledgeCheckAttempt attempt) =>
        attempt.SubmittedAt is not null && attempt.CorrectCount >= KnowledgeCheckRules.PassMark;

    // Null when the wait after a failed try is over.
    private DateTimeOffset? WaitUntil(KnowledgeCheckAttempt last)
    {
        var until = last.SubmittedAt!.Value + KnowledgeCheckRules.RetryWait;
        return until > clock.GetUtcNow() ? until : null;
    }

    private static AttemptPaper ReadPaper(KnowledgeCheckAttempt attempt) =>
        JsonSerializer.Deserialize<AttemptPaper>(attempt.Questions, Json)!;

    private static Dictionary<string, int> ReadAnswers(KnowledgeCheckAttempt attempt) =>
        JsonSerializer.Deserialize<Dictionary<string, int>>(attempt.Answers, Json)!;

    private static KnowledgeCheckAttemptView ToOpenView(KnowledgeCheckAttempt attempt, bool offered)
    {
        var paper = ReadPaper(attempt);
        return new KnowledgeCheckAttemptView(
            attempt.Id,
            attempt.CareerProfileKey,
            paper.ProfileName,
            offered,
            SubmittedAt: null,
            paper.Questions
                .Select(question => new KnowledgeCheckQuestionView(
                    question.Id, question.CompetencyName, question.Text, question.Options))
                .ToList(),
            ReadAnswers(attempt),
            Result: null);
    }

    private static DocumentOutcome<KnowledgeCheckStart> Started(KnowledgeCheckStart start) =>
        new DocumentOutcome<KnowledgeCheckStart>.Ok(start);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);
}
