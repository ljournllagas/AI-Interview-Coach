using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

// Resolves the exact document versions referenced by an Interview into display provenance.
internal static class InterviewDetailReader
{
    public static async Task<InterviewDetail> DetailAsync(
        AppDbContext db,
        Interview interview,
        decimal reservationPhp,
        CancellationToken ct)
    {
        var documents = await DocumentsAsync(db, interview, ct);
        return InterviewViews.Detail(interview, reservationPhp, documents.JobDescription, documents.Resume);
    }

    public static async Task<InterviewEnvelope> EnvelopeAsync(
        AppDbContext db,
        Interview interview,
        InterviewTurn? latestTurn,
        decimal reservationPhp,
        CancellationToken ct)
    {
        var documents = await DocumentsAsync(db, interview, ct);
        return InterviewViews.Envelope(
            interview,
            latestTurn,
            reservationPhp,
            documents.JobDescription,
            documents.Resume);
    }

    public static async Task<Dictionary<Guid, InterviewDocumentProvenance>> JobsAsync(
        AppDbContext db,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await db.JobDescriptionVersions
            .AsNoTracking()
            .Where(version => ids.Contains(version.Id))
            .Select(version => new
            {
                version.Id,
                version.JobDescriptionId,
                version.VersionNumber,
                Title = db.JobDescriptions
                    .Where(job => job.Id == version.JobDescriptionId)
                    .Select(job => job.Title)
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        return rows.ToDictionary(
            row => row.Id,
            row => new InterviewDocumentProvenance(
                row.JobDescriptionId,
                string.IsNullOrWhiteSpace(row.Title) ? "Untitled job description" : row.Title!,
                row.VersionNumber));
    }

    public static async Task<Dictionary<Guid, InterviewDocumentProvenance>> ResumesAsync(
        AppDbContext db,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await db.ResumeVersions
            .AsNoTracking()
            .Where(version => ids.Contains(version.Id))
            .Select(version => new
            {
                version.Id,
                version.ResumeId,
                version.VersionNumber,
                DisplayName = db.Resumes
                    .Where(resume => resume.Id == version.ResumeId)
                    .Select(resume => resume.DisplayName)
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        return rows.ToDictionary(
            row => row.Id,
            row => new InterviewDocumentProvenance(
                row.ResumeId,
                string.IsNullOrWhiteSpace(row.DisplayName) ? "Resume" : row.DisplayName,
                row.VersionNumber));
    }

    private static async Task<(InterviewDocumentProvenance? JobDescription, InterviewDocumentProvenance? Resume)> DocumentsAsync(
        AppDbContext db,
        Interview interview,
        CancellationToken ct)
    {
        var jobs = await JobsAsync(
            db,
            interview.JobDescriptionVersionId is { } jobVersionId ? [jobVersionId] : [],
            ct);
        var resumes = await ResumesAsync(
            db,
            interview.ResumeVersionId is { } resumeVersionId ? [resumeVersionId] : [],
            ct);

        return (
            interview.JobDescriptionVersionId is { } id && jobs.TryGetValue(id, out var job) ? job : null,
            interview.ResumeVersionId is { } resumeId && resumes.TryGetValue(resumeId, out var resume) ? resume : null);
    }
}
