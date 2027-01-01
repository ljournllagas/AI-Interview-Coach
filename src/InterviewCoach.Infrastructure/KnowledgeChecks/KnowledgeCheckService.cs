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
            return Started(new KnowledgeCheckStart(ToOpenView(open), false, null));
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
        return Started(new KnowledgeCheckStart(ToOpenView(created), true, null));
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

    // Only for an open attempt on a setting that offers the check.
    private static KnowledgeCheckAttemptView ToOpenView(KnowledgeCheckAttempt attempt)
    {
        var paper = ReadPaper(attempt);
        return new KnowledgeCheckAttemptView(
            attempt.Id,
            attempt.CareerProfileKey,
            paper.ProfileName,
            Offered: true,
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

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);
}
