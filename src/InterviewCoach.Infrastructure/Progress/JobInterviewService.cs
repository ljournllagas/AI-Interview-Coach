using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

public sealed class JobInterviewService(
    AppDbContext db,
    CareerProfileSelectionService selections,
    TimeProvider clock)
{
    private const int RowLimit = 30;
    private const int LabelLimit = 80;
    private const int DefaultHoursPerWeek = 5;
    private const int MaxHoursPerWeek = 40;
    private const int MaxDaysAhead = 365;

    private static readonly string[] TargetLevels =
    [
        InterviewTargetLevels.Junior, InterviewTargetLevels.Mid,
        InterviewTargetLevels.Senior, InterviewTargetLevels.Architect,
    ];

    private static readonly string[] Statuses =
        [JobInterviewStatuses.Planned, JobInterviewStatuses.Done, JobInterviewStatuses.Cancelled];

    public Task<IReadOnlyList<JobInterviewView>> ListAsync(CancellationToken ct) =>
        ViewsAsync(db.JobInterviews, ct);

    public async Task<JobInterviewView?> FindViewAsync(Guid id, CancellationToken ct) =>
        (await ViewsAsync(db.JobInterviews.Where(row => row.Id == id), ct)).SingleOrDefault();

    public async Task<DocumentOutcome<JobInterviewView>> CreateAsync(JobInterviewInput input, CancellationToken ct)
    {
        if (input.JobDescriptionId is { } jobId && !await db.JobDescriptions.AnyAsync(job => job.Id == jobId, ct))
        {
            return Failed(404, "JOB_DESCRIPTION_NOT_FOUND", "Job description not found.");
        }

        var now = clock.GetUtcNow();
        var errors = await ValidateAsync(input, existing: null, ct);
        if (errors.Count > 0)
        {
            return new DocumentOutcome<JobInterviewView>.Invalid(errors);
        }

        // The lock makes the count and the insert one step for each user (R21).
        var lockKey = $"job-interviews:{db.RequireUserId()}";
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
        if (await db.JobInterviews.CountAsync(ct) >= RowLimit)
        {
            return Failed(409, "JOB_INTERVIEW_LIMIT_REACHED", $"You can save at most {RowLimit} interview dates. Delete one on the Progress page to add another.");
        }

        var row = new JobInterview
        {
            Id = Guid.NewGuid(),
            JobDescriptionId = input.JobDescriptionId,
            Status = JobInterviewStatuses.Planned,
            HoursPerWeek = DefaultHoursPerWeek,
            CreatedAt = now,
        };
        Apply(row, input, now);
        row.Status = JobInterviewStatuses.Planned;
        db.JobInterviews.Add(row);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await OkAsync(row.Id, ct);
    }

    public async Task<DocumentOutcome<JobInterviewView>> UpdateAsync(Guid id, JobInterviewInput input, CancellationToken ct)
    {
        // The same lock as the record save, so a date change and a save cannot cross.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockRowAsync(db, id, ct);
        var row = await db.JobInterviews.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (row is null)
        {
            return Failed(404, "JOB_INTERVIEW_NOT_FOUND", "Interview date not found.");
        }

        var newDate = input.InterviewDate is { } date && date != row.InterviewDate;
        if (newDate && row.RecordedAt is not null)
        {
            return Failed(409, "JOB_INTERVIEW_RECORDED",
                "This interview has a record, so its date cannot change. Add the next round instead.");
        }

        var errors = await ValidateAsync(input, row, ct);
        if (errors.Count > 0)
        {
            return new DocumentOutcome<JobInterviewView>.Invalid(errors);
        }

        var wasDone = row.Status == JobInterviewStatuses.Done;
        Apply(row, input, clock.GetUtcNow());
        // A done interview that moves to a new date did not happen yet.
        if (newDate && wasDone)
        {
            row.Status = JobInterviewStatuses.Planned;
        }
        else if (row.RecordedAt is not null && row.Status == JobInterviewStatuses.Planned)
        {
            // A record means the interview happened; an old tab must not plan it again.
            row.Status = JobInterviewStatuses.Done;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await OkAsync(row.Id, ct);
    }

    public async Task<DocumentOutcome<bool>> DeleteAsync(Guid id, CancellationToken ct)
    {
        // The same lock as the record save, so a save never writes a row that was just deleted.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockRowAsync(db, id, ct);
        var deleted = await db.JobInterviews.Where(row => row.Id == id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);

        return deleted == 0
            ? new DocumentOutcome<bool>.Failed(404, "JOB_INTERVIEW_NOT_FOUND", "Interview date not found.")
            : new DocumentOutcome<bool>.Ok(true);
    }

    internal static Task LockRowAsync(AppDbContext db, Guid jobInterviewId, CancellationToken ct)
    {
        var key = $"job-interview:{jobInterviewId}";
        return db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    internal static DateOnly ManilaToday(DateTimeOffset now) =>
        DateOnly.FromDateTime(now.ToOffset(ProgressActivityRules.ManilaOffset).DateTime);

    private async Task<Dictionary<string, string[]>> ValidateAsync(
        JobInterviewInput input, JobInterview? existing, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();

        // An unchanged Career Profile or date is not checked again (R14, R17).
        if (existing is null || input.CareerProfileKey != existing.CareerProfileKey)
        {
            var selected = (await selections.ListAsync(ct)).Profiles;
            if (selected.All(profile => profile.ProfileKey != input.CareerProfileKey))
            {
                errors["careerProfileKey"] = ["Choose one of your selected Career Profiles."];
            }
        }

        if (!TargetLevels.Contains(input.TargetLevel))
        {
            errors["targetLevel"] = ["Choose a target level."];
        }

        if (input.Label?.Trim() is not { Length: > 0 and <= LabelLimit })
        {
            errors["label"] = [$"Enter a label of 1 to {LabelLimit} characters."];
        }

        if (!JobInterviewRoundTypes.All.Contains(input.RoundType))
        {
            errors["roundType"] = ["Choose a round type."];
        }

        var today = ManilaToday(clock.GetUtcNow());
        if (input.InterviewDate is not { } date
            || (date != existing?.InterviewDate && (date < today || date > today.AddDays(MaxDaysAhead))))
        {
            errors["interviewDate"] = [$"Choose a date from today to {MaxDaysAhead} days from today."];
        }

        if (input.HoursPerWeek is < 1 or > MaxHoursPerWeek)
        {
            errors["hoursPerWeek"] = [$"Enter 1 to {MaxHoursPerWeek} hours."];
        }

        if (existing is not null && input.Status is not null && !Statuses.Contains(input.Status))
        {
            errors["status"] = ["Choose a status."];
        }

        return errors;
    }

    // Call only with validated input. Omitted hours and status keep the row's value.
    private static void Apply(JobInterview row, JobInterviewInput input, DateTimeOffset now)
    {
        row.CareerProfileKey = input.CareerProfileKey!;
        row.TargetLevel = input.TargetLevel!;
        row.Label = input.Label!.Trim();
        row.RoundType = input.RoundType!;
        row.InterviewDate = input.InterviewDate!.Value;
        row.HoursPerWeek = input.HoursPerWeek ?? row.HoursPerWeek;
        row.Status = input.Status ?? row.Status;
        row.UpdatedAt = now;
    }

    private async Task<IReadOnlyList<JobInterviewView>> ViewsAsync(IQueryable<JobInterview> query, CancellationToken ct)
    {
        var rows = await query.AsNoTracking()
            .OrderBy(row => row.InterviewDate)
            .ThenBy(row => row.CreatedAt)
            .ToListAsync(ct);
        var jobIds = rows.Select(row => row.JobDescriptionId).OfType<Guid>().ToList();
        var jobs = await db.JobDescriptions.AsNoTracking()
            .Where(job => jobIds.Contains(job.Id))
            .ToDictionaryAsync(job => job.Id, ct);
        var profileKeys = rows.Select(row => row.CareerProfileKey).Distinct().ToList();
        var profileNames = await db.CareerProfiles.AsNoTracking()
            .Where(profile => profileKeys.Contains(profile.ProfileKey))
            .ToDictionaryAsync(profile => profile.ProfileKey, profile => profile.DisplayName, ct);

        return
        [
            .. rows.Select(row =>
            {
                var job = row.JobDescriptionId is { } jobId ? jobs.GetValueOrDefault(jobId) : null;
                return new JobInterviewView(
                    row.Id, row.JobDescriptionId, job?.Title, job?.Status == "archived", row.CareerProfileKey,
                    profileNames.GetValueOrDefault(row.CareerProfileKey, row.CareerProfileKey), row.TargetLevel,
                    row.Label, row.RoundType, row.InterviewDate, row.HoursPerWeek, row.Status,
                    row.CreatedAt, row.UpdatedAt, row.RecordedAt);
            }),
        ];
    }

    private async Task<DocumentOutcome<JobInterviewView>> OkAsync(Guid id, CancellationToken ct) =>
        new DocumentOutcome<JobInterviewView>.Ok((await FindViewAsync(id, ct))!);

    private static DocumentOutcome<JobInterviewView> Failed(int status, string code, string detail) =>
        new DocumentOutcome<JobInterviewView>.Failed(status, code, detail);
}
