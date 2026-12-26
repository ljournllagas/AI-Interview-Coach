using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

// Writes no log line: a record holds what a real interviewer asked (R20).
public sealed class JobInterviewRecordService(
    AppDbContext db,
    LearningPlanService learningPlans,
    TimeProvider clock)
{
    private const int QuestionLimit = 30;
    private const int QuestionLength = 1000;
    private const int TextLength = 2000;

    public async Task<DocumentOutcome<JobInterviewRecordView>> ReadAsync(Guid id, CancellationToken ct)
    {
        var row = await db.JobInterviews.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        return row is null ? NotFound() : await OkAsync(row, ct);
    }

    public async Task<DocumentOutcome<JobInterviewRecordView>> SaveAsync(
        Guid id, JobInterviewRecordInput input, CancellationToken ct)
    {
        // The lock makes the version check and the write one step.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await JobInterviewService.LockRowAsync(db, id, ct);
        var row = await db.JobInterviews.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (row is null)
        {
            return NotFound();
        }

        if (row.Status == JobInterviewStatuses.Cancelled)
        {
            return Conflict("JOB_INTERVIEW_CANCELLED", "This interview is cancelled, so its record cannot change.");
        }

        var now = clock.GetUtcNow();
        if (row.InterviewDate > JobInterviewService.ManilaToday(now))
        {
            return Conflict("JOB_INTERVIEW_NOT_YET", "The record opens on the interview date.");
        }

        if (input.RecordedAt != row.RecordedAt)
        {
            return Conflict("JOB_INTERVIEW_RECORD_CHANGED", "This record changed in another place. Reload to see the newest one.");
        }

        // The column keeps microseconds, and the next save must send back exactly what it holds.
        var stamp = new DateTimeOffset(now.UtcTicks - (now.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
        if (row.RecordedAt is { } last && stamp <= last)
        {
            stamp = last.AddMicroseconds(1);
        }

        var errors = new Dictionary<string, string[]>();
        var notes = Clean(input.Notes);
        if (input.Result is not null && !JobInterviewResults.All.Contains(input.Result))
        {
            errors["result"] = ["Choose a result."];
        }

        if (notes?.Length > TextLength)
        {
            errors["notes"] = [$"Enter at most {TextLength} characters."];
        }

        var stored = await db.JobInterviewQuestions
            .Where(question => question.JobInterviewId == id)
            .ToDictionaryAsync(question => question.Id, ct);
        var kept = new HashSet<Guid>();
        if (input.Questions is not { Count: <= QuestionLimit } items)
        {
            // A missing list is an error, so a broken client cannot delete every question and drill.
            errors["questions"] = [$"Send a list of at most {QuestionLimit} questions."];
        }
        else
        {
            var options = await CompetencyOptionsAsync(row.CareerProfileKey, ct);
            for (var index = 0; index < items.Count; index++)
            {
                SaveQuestion(items[index], index, id, stamp, stored, kept, options, errors);
            }
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<JobInterviewRecordView>.Invalid(errors);
        }

        // The database deletes the drills of a removed question.
        db.JobInterviewQuestions.RemoveRange(stored.Values.Where(question => !kept.Contains(question.Id)));
        row.Result = input.Result;
        row.Notes = notes;
        row.RecordedAt = stamp;
        row.Status = JobInterviewStatuses.Done;
        row.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await OkAsync(row, ct);
    }

    internal static bool IsBehavioral(string? key) =>
        key == BehavioralThemes.QuestionType || BehavioralThemes.IsBehavioralKey(key);

    // Adds or changes one tracked question. Nothing is saved when any question adds an error.
    private void SaveQuestion(
        RecordQuestionInput? item,
        int index,
        Guid jobInterviewId,
        DateTimeOffset stamp,
        Dictionary<Guid, JobInterviewQuestion> stored,
        HashSet<Guid> kept,
        IReadOnlyList<PrepBriefCompetencyOption> options,
        Dictionary<string, string[]> errors)
    {
        void Error(string field, string message) => errors[$"questions[{index}].{field}"] = [message];

        var text = Clean(item?.Question) ?? string.Empty;
        if (item is null || text.Length is 0 or > QuestionLength)
        {
            Error("question", $"Enter a question of 1 to {QuestionLength} characters.");
            return;
        }

        JobInterviewQuestion? question = null;
        if (item.Id is { } itemId && (!stored.TryGetValue(itemId, out question) || !kept.Add(itemId)))
        {
            Error("id", "This question is not in the record.");
            return;
        }

        var answer = Clean(item.MyAnswer);
        if (answer?.Length > TextLength)
        {
            Error("myAnswer", $"Enter at most {TextLength} characters.");
        }

        if (item.SelfRating is not null && !JobInterviewSelfRatings.All.Contains(item.SelfRating))
        {
            Error("selfRating", "Choose how it went.");
        }

        var type = item.QuestionType ?? JobInterviewQuestionTypes.Technical;
        if (!JobInterviewQuestionTypes.All.Contains(type))
        {
            Error("questionType", "Choose a question type.");
        }

        string? key;
        if (type == JobInterviewQuestionTypes.Behavioral)
        {
            key = BehavioralThemes.Find(item.CompetencyKey)?.Key ?? BehavioralThemes.QuestionType;
        }
        else if (string.IsNullOrWhiteSpace(item.CompetencyKey) || IsBehavioral(item.CompetencyKey))
        {
            key = PrepBriefCompetencyMatcher.Match(text, options)?.Key;
        }
        else
        {
            key = item.CompetencyKey;
            if (key != question?.CompetencyKey && options.All(option => option.Key != key))
            {
                Error("competencyKey", "Choose a competency of this Career Profile.");
            }
        }

        if (question is null)
        {
            question = new JobInterviewQuestion { Id = Guid.NewGuid(), JobInterviewId = jobInterviewId, CreatedAt = stamp };
            db.JobInterviewQuestions.Add(question);
        }

        question.Sequence = index + 1;
        question.Question = text;
        question.MyAnswer = answer;
        question.SelfRating = item.SelfRating;
        question.CompetencyKey = key;
        question.QuestionType = type;
        question.UpdatedAt = stamp;
    }

    // Empty when the profile is inactive: then only a stored key is accepted and nothing matches.
    private async Task<IReadOnlyList<PrepBriefCompetencyOption>> CompetencyOptionsAsync(
        string profileKey, CancellationToken ct)
    {
        var profile = await ProgressProfileContext.LoadAsync(db, profileKey, ct);
        if (profile is null)
        {
            return [];
        }

        return
        [
            .. (await learningPlans.LoadCompetenciesAsync(profile, ct))
                .Where(row => !IsBehavioral(row.CompetencyKey))
                .Select(row => new PrepBriefCompetencyOption(
                    row.CompetencyKey, row.DisplayName, row.Description, row.LevelExpectations, row.SortOrder)),
        ];
    }

    private async Task<DocumentOutcome<JobInterviewRecordView>> OkAsync(JobInterview row, CancellationToken ct)
    {
        var questions = await db.JobInterviewQuestions.AsNoTracking()
            .Where(question => question.JobInterviewId == row.Id)
            .OrderBy(question => question.Sequence)
            .Select(question => new RecordQuestionView(
                question.Id, question.Question, question.MyAnswer, question.SelfRating, question.CompetencyKey,
                question.QuestionType,
                db.PracticeDrills.Any(drill => drill.SourceJobInterviewQuestionId == question.Id)))
            .ToListAsync(ct);

        return new DocumentOutcome<JobInterviewRecordView>.Ok(new JobInterviewRecordView(
            row.Id, row.JobDescriptionId, row.Label, row.CareerProfileKey, row.TargetLevel, row.InterviewDate,
            row.Status, row.Result, row.Notes, row.RecordedAt, questions));
    }

    // PostgreSQL rejects NUL in text, so it is removed here.
    private static string? Clean(string? value)
    {
        var text = value?.Replace("\0", string.Empty).Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static DocumentOutcome<JobInterviewRecordView> NotFound() =>
        new DocumentOutcome<JobInterviewRecordView>.Failed(404, "JOB_INTERVIEW_NOT_FOUND", "Interview date not found.");

    private static DocumentOutcome<JobInterviewRecordView> Conflict(string code, string detail) =>
        new DocumentOutcome<JobInterviewRecordView>.Failed(409, code, detail);
}
