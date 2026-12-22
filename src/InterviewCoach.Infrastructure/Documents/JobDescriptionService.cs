using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Documents;

public sealed class JobDescriptionService(
    AppDbContext db,
    AnalysisFlow flow,
    DocumentAnalyzer analyzer,
    TimeProvider time)
{
    public const string ParserVersion = "paste-1";

    private const int MaxTextLength = 50_000;
    private const int MaxNameLength = 200;
    private const string InvalidText = "Paste between 1 and 50,000 characters.";
    private const string InvalidName = "Use at most 200 characters.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<JobDescriptionSummary>> ListAsync(string status, CancellationToken ct)
    {
        var jobs = await db.JobDescriptions
            .AsNoTracking()
            .Where(job => job.Status == status)
            .OrderByDescending(job => job.UpdatedAt)
            .ToListAsync(ct);

        var ids = jobs.Select(job => job.Id).ToList();
        var latestStatuses = await db.JobDescriptionVersions
            .AsNoTracking()
            .Where(version => ids.Contains(version.JobDescriptionId))
            .Where(version => db.JobDescriptions.Any(job =>
                job.Id == version.JobDescriptionId && job.LatestVersionNumber == version.VersionNumber))
            .ToDictionaryAsync(version => version.JobDescriptionId, version => version.AnalysisStatus, ct);

        return jobs
            .Select(job => new JobDescriptionSummary(
                job.Id,
                job.Title,
                job.Company,
                job.Status,
                job.LatestVersionNumber,
                latestStatuses[job.Id],
                job.UpdatedAt))
            .ToList();
    }

    public async Task<DocumentOutcome<JobDescriptionDetail>> GetAsync(Guid id, CancellationToken ct) =>
        await DetailAsync(id, ct) is { } detail
            ? new DocumentOutcome<JobDescriptionDetail>.Ok(detail)
            : Failed<JobDescriptionDetail>(DocumentErrors.JobDescriptionNotFound);

    public async Task<DocumentOutcome<JobDescriptionDetail>> CreateAsync(
        CreateJobDescriptionInput input,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var text = input.Text?.Trim();
        if (text is null || text.Length < 1 || text.Length > MaxTextLength)
        {
            errors["text"] = [InvalidText];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<JobDescriptionDetail>.Invalid(errors);
        }

        var now = time.GetUtcNow();
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var version = new JobDescriptionVersion
        {
            Id = Guid.NewGuid(),
            JobDescriptionId = job.Id,
            VersionNumber = 1,
            RawText = text!,
            AnalysisStatus = AnalysisStatuses.Pending,
            CreatedAt = now,
            UpdatedAt = now,
        };
        AnalysisFlow.ResetForNewText(version, text!, now);
        db.JobDescriptions.Add(job);
        db.JobDescriptionVersions.Add(version);
        await db.SaveChangesAsync(ct);

        var result = await flow.AnalyzeLatestAsync(
            DocumentKinds.JobDescription,
            version,
            text!,
            ParserVersion,
            force: false,
            CopyLatest(version),
            FillTitleFromAnalysis,
            ct);

        if (result.KeptError is not null)
        {
            return new DocumentOutcome<JobDescriptionDetail>.AiFailed(result.KeptError);
        }

        await TouchAsync(job, ct);

        return new DocumentOutcome<JobDescriptionDetail>.Ok((await DetailAsync(job.Id, ct))!);
    }

    public async Task<DocumentOutcome<JobDescriptionDetail>> UpdateAsync(
        Guid id,
        UpdateJobDescriptionInput input,
        CancellationToken ct)
    {
        var job = await db.JobDescriptions.FirstOrDefaultAsync(job => job.Id == id, ct);
        if (job is null)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.JobDescriptionNotFound);
        }

        var latest = await LatestAsync(job, ct);
        if (latest is null)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.DocumentVersionNotFound);
        }

        var errors = new Dictionary<string, string[]>();
        var title = input.Title?.Trim();
        if (title?.Length > MaxNameLength)
        {
            errors["title"] = [InvalidName];
        }

        var company = input.Company?.Trim();
        if (company?.Length > MaxNameLength)
        {
            errors["company"] = [InvalidName];
        }

        var text = input.Text?.Trim();
        if (text is not null && (text.Length < 1 || text.Length > MaxTextLength))
        {
            errors["text"] = [InvalidText];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<JobDescriptionDetail>.Invalid(errors);
        }

        var now = time.GetUtcNow();
        var changed = false;

        if (input.Title is not null)
        {
            job.Title = title!.Length == 0 ? null : title;
            job.TitleIsUserSet = title.Length > 0;
            changed = true;
        }

        if (input.Company is not null)
        {
            job.Company = company!.Length == 0 ? null : company;
            changed = true;
        }

        if (text is not null && latest.TextHash != TextHash.Compute(text))
        {
            var target = latest;
            if (CopyOnWrite.Decide(latest.VersionNumber, job.LatestVersionNumber, latest.UsedAt) == VersionEdit.Copy)
            {
                target = await CopyLatest(latest)(ct);
            }

            target.RawText = text;
            AnalysisFlow.ResetForNewText(target, text, now);
            job.UpdatedAt = now;
            await db.SaveChangesAsync(ct);

            var result = await flow.AnalyzeLatestAsync(
                DocumentKinds.JobDescription,
                target,
                text,
                ParserVersion,
                force: false,
                CopyLatest(target),
                FillTitleFromAnalysis,
                ct);

            if (result.KeptError is not null)
            {
                return new DocumentOutcome<JobDescriptionDetail>.AiFailed(result.KeptError);
            }

            changed = true;
        }

        if (changed)
        {
            await TouchAsync(job, ct);
        }

        return new DocumentOutcome<JobDescriptionDetail>.Ok((await DetailAsync(id, ct))!);
    }

    public async Task<DocumentOutcome<JobDescriptionDetail>> SaveAnalysisAsync(
        Guid id,
        Guid versionId,
        JsonElement analysis,
        CancellationToken ct)
    {
        var job = await db.JobDescriptions.FirstOrDefaultAsync(job => job.Id == id, ct);
        if (job is null)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.JobDescriptionNotFound);
        }

        var version = await db.JobDescriptionVersions
            .FirstOrDefaultAsync(version => version.Id == versionId && version.JobDescriptionId == id, ct);
        if (version is null)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.DocumentVersionNotFound);
        }

        if (version.VersionNumber != job.LatestVersionNumber)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.DocumentVersionNotLatest);
        }

        var catalogueKeys = (await analyzer.ActiveCatalogueAsync(ct))
            .Select(skill => skill.Key)
            .ToHashSet(StringComparer.Ordinal);
        var validation = AnalysisValidator.Validate(DocumentKinds.JobDescription, analysis, catalogueKeys);
        if (!validation.IsValid)
        {
            return new DocumentOutcome<JobDescriptionDetail>.Invalid(new Dictionary<string, string[]>
            {
                [validation.ErrorPath!] = [validation.ErrorMessage!],
            });
        }

        var target = version;
        if (version.UsedAt is not null)
        {
            target = await CopyLatest(version)(ct);
        }

        var key = await analyzer.SaveEditAsync(
            DocumentKinds.JobDescription, version.RawText, ParserVersion, validation.Json!, ct);
        target.Analysis = validation.Json;
        target.AnalysisEdited = true;
        target.AnalysisStatus = AnalysisStatuses.Completed;
        target.TextHash = key.TextHash;
        target.ParserVersion = key.ParserVersion;
        target.PromptVersion = key.PromptVersion;
        target.ModelId = key.ModelId;
        target.UpdatedAt = time.GetUtcNow();
        job.UpdatedAt = target.UpdatedAt;
        await db.SaveChangesAsync(ct);

        return new DocumentOutcome<JobDescriptionDetail>.Ok((await DetailAsync(id, ct))!);
    }

    public async Task<DocumentOutcome<JobDescriptionDetail>> AnalyzeAsync(
        Guid id,
        bool force,
        CancellationToken ct)
    {
        var job = await db.JobDescriptions.FirstOrDefaultAsync(job => job.Id == id, ct);
        if (job is null)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.JobDescriptionNotFound);
        }

        var latest = await LatestAsync(job, ct);
        if (latest is null)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.DocumentVersionNotFound);
        }

        var result = await flow.AnalyzeLatestAsync(
            DocumentKinds.JobDescription,
            latest,
            latest.RawText,
            ParserVersion,
            force,
            CopyLatest(latest),
            FillTitleFromAnalysis,
            ct);

        if (result.KeptError is not null)
        {
            return new DocumentOutcome<JobDescriptionDetail>.AiFailed(result.KeptError);
        }

        await TouchAsync(job, ct);

        return new DocumentOutcome<JobDescriptionDetail>.Ok((await DetailAsync(id, ct))!);
    }

    public async Task<DocumentOutcome<JobDescriptionDetail>> SetStatusAsync(
        Guid id,
        string status,
        CancellationToken ct)
    {
        var job = await db.JobDescriptions.FirstOrDefaultAsync(job => job.Id == id, ct);
        if (job is null)
        {
            return Failed<JobDescriptionDetail>(DocumentErrors.JobDescriptionNotFound);
        }

        job.Status = status;
        await TouchAsync(job, ct);

        return new DocumentOutcome<JobDescriptionDetail>.Ok((await DetailAsync(id, ct))!);
    }

    private Func<CancellationToken, Task<JobDescriptionVersion>> CopyLatest(JobDescriptionVersion latest) =>
        async ct =>
        {
            var job = await db.JobDescriptions.SingleAsync(job => job.Id == latest.JobDescriptionId, ct);
            var now = time.GetUtcNow();
            var next = new JobDescriptionVersion
            {
                Id = Guid.NewGuid(),
                JobDescriptionId = latest.JobDescriptionId,
                VersionNumber = latest.VersionNumber + 1,
                RawText = latest.RawText,
                Analysis = latest.Analysis,
                AnalysisStatus = latest.AnalysisStatus,
                AnalysisEdited = latest.AnalysisEdited,
                TextHash = latest.TextHash,
                ParserVersion = latest.ParserVersion,
                PromptVersion = latest.PromptVersion,
                ModelId = latest.ModelId,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.JobDescriptionVersions.Add(next);
            job.LatestVersionNumber = next.VersionNumber;
            job.UpdatedAt = now;
            await db.SaveChangesAsync(ct);

            return next;
        };

    private void FillTitleFromAnalysis(JobDescriptionVersion version)
    {
        if (db.JobDescriptions.Find(version.JobDescriptionId) is not { } job || job.TitleIsUserSet)
        {
            return;
        }

        var analysis = JsonSerializer.Deserialize<JobDescriptionAnalysis>(version.Analysis!, JsonOptions)!;
        job.Title = string.IsNullOrEmpty(analysis.Title) ? null : analysis.Title;
        job.Company = analysis.Company;
    }

    private Task TouchAsync(JobDescription job, CancellationToken ct)
    {
        job.UpdatedAt = time.GetUtcNow();
        return db.SaveChangesAsync(ct);
    }

    private async Task<JobDescriptionVersion?> LatestAsync(JobDescription job, CancellationToken ct) =>
        await db.JobDescriptionVersions
            .FirstOrDefaultAsync(
                version => version.JobDescriptionId == job.Id && version.VersionNumber == job.LatestVersionNumber,
                ct);

    private async Task<JobDescriptionDetail?> DetailAsync(Guid id, CancellationToken ct)
    {
        var job = await db.JobDescriptions.AsNoTracking().FirstOrDefaultAsync(job => job.Id == id, ct);
        if (job is null)
        {
            return null;
        }

        var version = await db.JobDescriptionVersions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                version => version.JobDescriptionId == id && version.VersionNumber == job.LatestVersionNumber,
                ct);
        if (version is null)
        {
            return null;
        }

        return new JobDescriptionDetail(
            job.Id,
            job.Title,
            job.Company,
            job.Status,
            new JobDescriptionVersionView(
                version.Id,
                version.VersionNumber,
                version.RawText,
                version.Analysis is null ? null : await ReadAnalysisAsync(version, ct),
                version.AnalysisStatus,
                version.AnalysisEdited,
                version.UsedAt is not null,
                version.UpdatedAt));
    }

    private async Task<JsonElement> ReadAnalysisAsync(JobDescriptionVersion version, CancellationToken ct)
    {
        if (version.AnalysisStatus != AnalysisStatuses.Completed)
        {
            return JsonSerializer.Deserialize<JsonElement>(version.Analysis!);
        }

        var catalogueKeys = (await analyzer.ActiveCatalogueAsync(ct))
            .Select(skill => skill.Key)
            .ToHashSet(StringComparer.Ordinal);
        var normalized = AnalysisNormalizer.NormalizeStoredJson(
            DocumentKinds.JobDescription,
            version.Analysis!,
            catalogueKeys);
        return JsonSerializer.Deserialize<JsonElement>(normalized);
    }

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);
}
