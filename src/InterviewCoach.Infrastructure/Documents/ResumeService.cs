using System.Security.Cryptography;
using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.Infrastructure.Documents.Extraction;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Documents;

public sealed class ResumeService(
    AppDbContext db,
    AnalysisFlow flow,
    DocumentAnalyzer analyzer,
    IDocumentStorage storage,
    ResumeTextExtractor extractor,
    UploadTokens tokens,
    TimeProvider time)
{
    private const string Pdf = "application/pdf";
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string CompletedExtraction = "completed";
    private const string UntitledResume = "Untitled resume";

    private const string InvalidText = "Paste between 1 and 50,000 characters.";
    private const string InvalidName = "Use between 1 and 200 characters.";
    private const string MissingFile = "Choose a file.";
    private const string InvalidHash = "Invalid file hash.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ResumeSummary>> ListAsync(string status, CancellationToken ct)
    {
        var resumes = await db.Resumes
            .AsNoTracking()
            .Where(resume => resume.Status == status)
            .OrderByDescending(resume => resume.UpdatedAt)
            .ToListAsync(ct);

        var ids = resumes.Select(resume => resume.Id).ToList();
        var latest = await db.ResumeVersions
            .AsNoTracking()
            .Where(version => ids.Contains(version.ResumeId))
            .Where(version => db.Resumes.Any(resume =>
                resume.Id == version.ResumeId && resume.LatestVersionNumber == version.VersionNumber))
            .ToDictionaryAsync(
                version => version.ResumeId,
                version => new { version.ExtractionStatus, version.AnalysisStatus },
                ct);

        return resumes
            .Select(resume => new ResumeSummary(
                resume.Id,
                resume.DisplayName,
                resume.Status,
                resume.LatestVersionNumber,
                latest[resume.Id].ExtractionStatus,
                latest[resume.Id].AnalysisStatus,
                resume.UpdatedAt))
            .ToList();
    }

    public async Task<DocumentOutcome<ResumeDetail>> GetAsync(Guid id, CancellationToken ct) =>
        await DetailAsync(id, ct) is { } detail
            ? new DocumentOutcome<ResumeDetail>.Ok(detail)
            : Failed<ResumeDetail>(DocumentErrors.ResumeNotFound);

    public async Task<DocumentOutcome<UploadIntentResponse>> CreateUploadIntentAsync(
        UploadIntentInput input,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var fileName = input.FileName?.Trim();
        if (string.IsNullOrEmpty(fileName))
        {
            errors["fileName"] = [MissingFile];
        }

        var sha256 = input.Sha256?.Trim().ToLowerInvariant();
        if (sha256 is null || !IsSha256(sha256))
        {
            errors["sha256"] = [InvalidHash];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<UploadIntentResponse>.Invalid(errors);
        }

        if (!MatchesType(fileName!, input.ContentType))
        {
            return Failed<UploadIntentResponse>(DocumentErrors.UploadInvalidType);
        }

        if (input.SizeBytes <= 0 || input.SizeBytes > DocumentLimits.MaxFileBytes)
        {
            return Failed<UploadIntentResponse>(DocumentErrors.UploadTooLarge);
        }

        if (input.ResumeId is { } resumeId
            && !await db.Resumes.AnyAsync(resume => resume.Id == resumeId, ct))
        {
            return Failed<UploadIntentResponse>(DocumentErrors.ResumeNotFound);
        }

        var uploadId = Guid.NewGuid();
        var upload = storage.CreateUploadUrl(
            $"incoming/{uploadId:D}", input.ContentType!, DocumentLimits.UploadUrlLifetime);
        var ticket = new UploadTicket(
            uploadId, fileName!, input.ContentType!, input.SizeBytes, sha256!, input.ResumeId);
        var requiredHeaders = new Dictionary<string, string> { ["Content-Type"] = input.ContentType! };

        return new DocumentOutcome<UploadIntentResponse>.Ok(
            new UploadIntentResponse(tokens.Create(ticket, upload.ExpiresAt), upload.Url, requiredHeaders, upload.ExpiresAt));
    }

    public async Task<DocumentOutcome<CompletedUpload>> CompleteUploadAsync(
        CompleteUploadInput input,
        CancellationToken ct)
    {
        var ticket = input.UploadId is { Length: > 0 } token ? tokens.Read(token) : null;
        if (ticket is null)
        {
            return Failed<CompletedUpload>(DocumentErrors.UploadInvalid);
        }

        var existing = await db.ResumeVersions
            .AsNoTracking()
            .FirstOrDefaultAsync(version => version.UploadId == ticket.UploadId, ct);
        if (existing is not null)
        {
            return await ReplayAsync(existing.ResumeId, ct);
        }

        var incomingKey = $"incoming/{ticket.UploadId:D}";
        var stored = await storage.ReadAsync(incomingKey, DocumentLimits.MaxFileBytes, ct);
        if (stored?.Content is null)
        {
            if (stored is not null)
            {
                await DeleteQuietlyAsync(incomingKey, ct);
            }

            return Failed<CompletedUpload>(DocumentErrors.UploadInvalid);
        }

        var content = stored.Content;
        if (stored.SizeBytes != ticket.SizeBytes || content.LongLength != ticket.SizeBytes)
        {
            await DeleteQuietlyAsync(incomingKey, ct);
            return Failed<CompletedUpload>(DocumentErrors.UploadInvalid);
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(content));
        if (!string.Equals(hash, ticket.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            await DeleteQuietlyAsync(incomingKey, ct);
            return Failed<CompletedUpload>(DocumentErrors.UploadInvalid);
        }

        if (!HasSignature(content, ticket.ContentType))
        {
            await DeleteQuietlyAsync(incomingKey, ct);
            return Failed<CompletedUpload>(DocumentErrors.UploadInvalidType);
        }

        var extraction = await extractor.ExtractAsync(content, ticket.ContentType, ct);

        var now = time.GetUtcNow();
        Resume resume;
        int versionNumber;
        if (ticket.ResumeId is { } resumeId)
        {
            var found = await db.Resumes.FirstOrDefaultAsync(resume => resume.Id == resumeId, ct);
            if (found is null)
            {
                await DeleteQuietlyAsync(incomingKey, ct);
                return Failed<CompletedUpload>(DocumentErrors.ResumeNotFound);
            }

            resume = found;
            versionNumber = resume.LatestVersionNumber + 1;
        }
        else
        {
            resume = new Resume
            {
                Id = Guid.NewGuid(),
                DisplayName = DisplayNameFrom(ticket.FileName),
                Status = "active",
                LatestVersionNumber = 1,
                CreatedAt = now,
                UpdatedAt = now,
            };
            versionNumber = 1;
        }

        var version = new ResumeVersion
        {
            Id = Guid.NewGuid(),
            ResumeId = resume.Id,
            VersionNumber = versionNumber,
            OriginalFileName = BaseName(ticket.FileName),
            ContentType = ticket.ContentType,
            FileSizeBytes = stored.SizeBytes,
            FileHash = hash,
            ExtractedText = extraction.Text,
            ExtractionStatus = extraction.Status,
            ExtractionError = extraction.Error,
            UploadId = ticket.UploadId,
            AnalysisStatus = AnalysisStatuses.Pending,
            TextHash = extraction.Text is null ? null : TextHash.Compute(extraction.Text),
            CreatedAt = now,
            UpdatedAt = now,
        };
        var permanentKey = $"resumes/{resume.Id}/{version.Id}{ExtensionFor(ticket.ContentType)}";
        version.R2ObjectKey = permanentKey;

        await storage.CopyAsync(incomingKey, permanentKey, ct);

        if (ticket.ResumeId is null)
        {
            db.Resumes.Add(resume);
        }
        else
        {
            resume.LatestVersionNumber = versionNumber;
            resume.UpdatedAt = now;
        }

        db.ResumeVersions.Add(version);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (IsDuplicateUpload(exception))
        {
            await DeleteQuietlyAsync(permanentKey, ct);
            db.ChangeTracker.Clear();
            var replay = await db.ResumeVersions
                .AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.UploadId == ticket.UploadId, ct);
            if (replay is null)
            {
                throw;
            }

            return await ReplayAsync(replay.ResumeId, ct);
        }
        catch
        {
            await DeleteQuietlyAsync(permanentKey, ct);
            throw;
        }

        await DeleteQuietlyAsync(incomingKey, ct);

        if (extraction.Status == CompletedExtraction)
        {
            var result = await flow.AnalyzeLatestAsync(
                DocumentKinds.Resume,
                version,
                extraction.Text!,
                ParserVersion(ticket.ContentType),
                force: false,
                CopyLatest(version),
                null,
                ct);

            if (result.KeptError is not null)
            {
                return new DocumentOutcome<CompletedUpload>.AiFailed(result.KeptError);
            }
        }

        resume.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return new DocumentOutcome<CompletedUpload>.Ok(
            new CompletedUpload((await DetailAsync(resume.Id, ct))!, Created: true));
    }

    public async Task<DocumentOutcome<ResumeDetail>> RenameAsync(
        Guid id,
        RenameResumeInput input,
        CancellationToken ct)
    {
        var resume = await db.Resumes.FirstOrDefaultAsync(resume => resume.Id == id, ct);
        if (resume is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.ResumeNotFound);
        }

        var displayName = input.DisplayName?.Trim();
        if (displayName is null || displayName.Length < 1 || displayName.Length > DocumentLimits.MaxNameLength)
        {
            return new DocumentOutcome<ResumeDetail>.Invalid(
                new Dictionary<string, string[]> { ["displayName"] = [InvalidName] });
        }

        resume.DisplayName = displayName;
        resume.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return new DocumentOutcome<ResumeDetail>.Ok((await DetailAsync(id, ct))!);
    }

    public async Task<DocumentOutcome<ResumeDetail>> UpdateExtractedTextAsync(
        Guid id,
        Guid versionId,
        UpdateTextInput input,
        CancellationToken ct)
    {
        var resume = await db.Resumes.FirstOrDefaultAsync(resume => resume.Id == id, ct);
        if (resume is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.ResumeNotFound);
        }

        var version = await db.ResumeVersions
            .FirstOrDefaultAsync(version => version.Id == versionId && version.ResumeId == id, ct);
        if (version is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentVersionNotFound);
        }

        if (version.VersionNumber != resume.LatestVersionNumber)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentVersionNotLatest);
        }

        if (version.ExtractionStatus != CompletedExtraction)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentExtractionFailed);
        }

        var text = input.Text?.Trim();
        if (text is null || text.Length < 1 || text.Length > DocumentLimits.MaxTextLength)
        {
            return new DocumentOutcome<ResumeDetail>.Invalid(
                new Dictionary<string, string[]> { ["text"] = [InvalidText] });
        }

        if (version.TextHash == TextHash.Compute(text))
        {
            return new DocumentOutcome<ResumeDetail>.Ok((await DetailAsync(id, ct))!);
        }

        var now = time.GetUtcNow();
        var target = version;
        if (CopyOnWrite.Decide(version.VersionNumber, resume.LatestVersionNumber, version.UsedAt) == VersionEdit.Copy)
        {
            target = await CopyLatest(version)(ct);
        }

        target.ExtractedText = text;
        AnalysisFlow.ResetForNewText(target, text, now);
        resume.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        var result = await flow.AnalyzeLatestAsync(
            DocumentKinds.Resume,
            target,
            text,
            ParserVersion(target.ContentType),
            force: false,
            CopyLatest(target),
            null,
            ct);

        if (result.KeptError is not null)
        {
            return new DocumentOutcome<ResumeDetail>.AiFailed(result.KeptError);
        }

        resume.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return new DocumentOutcome<ResumeDetail>.Ok((await DetailAsync(id, ct))!);
    }

    public async Task<DocumentOutcome<ResumeDetail>> SaveAnalysisAsync(
        Guid id,
        Guid versionId,
        JsonElement analysis,
        CancellationToken ct)
    {
        var resume = await db.Resumes.FirstOrDefaultAsync(resume => resume.Id == id, ct);
        if (resume is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.ResumeNotFound);
        }

        var version = await db.ResumeVersions
            .FirstOrDefaultAsync(version => version.Id == versionId && version.ResumeId == id, ct);
        if (version is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentVersionNotFound);
        }

        if (version.VersionNumber != resume.LatestVersionNumber)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentVersionNotLatest);
        }

        if (version.ExtractionStatus != CompletedExtraction)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentExtractionFailed);
        }

        var catalogueKeys = (await analyzer.ActiveCatalogueAsync(ct))
            .Select(skill => skill.Key)
            .ToHashSet(StringComparer.Ordinal);
        var validation = AnalysisValidator.Validate(DocumentKinds.Resume, analysis, catalogueKeys);
        if (!validation.IsValid)
        {
            return new DocumentOutcome<ResumeDetail>.Invalid(new Dictionary<string, string[]>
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
            DocumentKinds.Resume, version.ExtractedText!, ParserVersion(version.ContentType), validation.Json!, ct);
        target.Analysis = validation.Json;
        target.AnalysisEdited = true;
        target.AnalysisStatus = AnalysisStatuses.Completed;
        target.TextHash = key.TextHash;
        target.ParserVersion = key.ParserVersion;
        target.PromptVersion = key.PromptVersion;
        target.ModelId = key.ModelId;
        target.UpdatedAt = time.GetUtcNow();
        resume.UpdatedAt = target.UpdatedAt;
        await db.SaveChangesAsync(ct);

        return new DocumentOutcome<ResumeDetail>.Ok((await DetailAsync(id, ct))!);
    }

    public async Task<DocumentOutcome<ResumeDetail>> AnalyzeAsync(
        Guid id,
        bool force,
        CancellationToken ct)
    {
        var resume = await db.Resumes.FirstOrDefaultAsync(resume => resume.Id == id, ct);
        if (resume is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.ResumeNotFound);
        }

        var latest = await LatestAsync(resume, ct);
        if (latest is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentVersionNotFound);
        }

        if (latest.ExtractionStatus != CompletedExtraction)
        {
            return Failed<ResumeDetail>(DocumentErrors.DocumentExtractionFailed);
        }

        var result = await flow.AnalyzeLatestAsync(
            DocumentKinds.Resume,
            latest,
            latest.ExtractedText!,
            ParserVersion(latest.ContentType),
            force,
            CopyLatest(latest),
            null,
            ct);

        if (result.KeptError is not null)
        {
            return new DocumentOutcome<ResumeDetail>.AiFailed(result.KeptError);
        }

        resume.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return new DocumentOutcome<ResumeDetail>.Ok((await DetailAsync(id, ct))!);
    }

    public async Task<DocumentOutcome<ResumeDetail>> SetStatusAsync(
        Guid id,
        string status,
        CancellationToken ct)
    {
        var resume = await db.Resumes.FirstOrDefaultAsync(resume => resume.Id == id, ct);
        if (resume is null)
        {
            return Failed<ResumeDetail>(DocumentErrors.ResumeNotFound);
        }

        resume.Status = status;
        resume.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return new DocumentOutcome<ResumeDetail>.Ok((await DetailAsync(id, ct))!);
    }

    private Func<CancellationToken, Task<ResumeVersion>> CopyLatest(ResumeVersion latest) =>
        async ct =>
        {
            var resume = await db.Resumes.SingleAsync(resume => resume.Id == latest.ResumeId, ct);
            var now = time.GetUtcNow();
            var next = new ResumeVersion
            {
                Id = Guid.NewGuid(),
                ResumeId = latest.ResumeId,
                VersionNumber = latest.VersionNumber + 1,
                R2ObjectKey = string.Empty,
                OriginalFileName = latest.OriginalFileName,
                ContentType = latest.ContentType,
                FileSizeBytes = latest.FileSizeBytes,
                FileHash = latest.FileHash,
                ExtractedText = latest.ExtractedText,
                ExtractionStatus = latest.ExtractionStatus,
                ExtractionError = latest.ExtractionError,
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
            var key = $"resumes/{latest.ResumeId}/{next.Id}{ExtensionFor(latest.ContentType)}";
            next.R2ObjectKey = key;

            await storage.CopyAsync(latest.R2ObjectKey, key, ct);
            db.ResumeVersions.Add(next);
            resume.LatestVersionNumber = next.VersionNumber;
            resume.UpdatedAt = now;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                await DeleteQuietlyAsync(key, ct);
                throw;
            }

            return next;
        };

    private async Task<DocumentOutcome<CompletedUpload>> ReplayAsync(Guid resumeId, CancellationToken ct)
    {
        var detail = await DetailAsync(resumeId, ct);
        return detail is null
            ? Failed<CompletedUpload>(DocumentErrors.ResumeNotFound)
            : new DocumentOutcome<CompletedUpload>.Ok(new CompletedUpload(detail, Created: false));
    }

    private async Task DeleteQuietlyAsync(string key, CancellationToken ct)
    {
        try
        {
            await storage.DeleteAsync(key, ct);
        }
        catch
        {
            // A failed lifecycle delete is removed by the R2 rule; it never fails the request.
        }
    }

    private async Task<ResumeVersion?> LatestAsync(Resume resume, CancellationToken ct) =>
        await db.ResumeVersions
            .FirstOrDefaultAsync(
                version => version.ResumeId == resume.Id && version.VersionNumber == resume.LatestVersionNumber,
                ct);

    private async Task<ResumeDetail?> DetailAsync(Guid id, CancellationToken ct)
    {
        var resume = await db.Resumes.AsNoTracking().FirstOrDefaultAsync(resume => resume.Id == id, ct);
        if (resume is null)
        {
            return null;
        }

        var version = await db.ResumeVersions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                version => version.ResumeId == id && version.VersionNumber == resume.LatestVersionNumber,
                ct);
        if (version is null)
        {
            return null;
        }

        return new ResumeDetail(
            resume.Id,
            resume.DisplayName,
            resume.Status,
            new ResumeVersionView(
                version.Id,
                version.VersionNumber,
                version.OriginalFileName,
                version.ContentType,
                version.FileSizeBytes,
                version.ExtractionStatus,
                version.ExtractionError,
                version.ExtractedText,
                version.Analysis is null ? null : JsonSerializer.Deserialize<JsonElement>(version.Analysis),
                version.AnalysisStatus,
                version.AnalysisEdited,
                version.UsedAt is not null,
                version.UpdatedAt));
    }

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static string ParserVersion(string contentType) =>
        contentType == Pdf ? ResumeTextExtractor.PdfParserVersion : ResumeTextExtractor.DocxParserVersion;

    private static string ExtensionFor(string contentType) =>
        contentType == Pdf ? ".pdf" : ".docx";

    private static bool MatchesType(string fileName, string? contentType) =>
        (Path.GetExtension(fileName).ToLowerInvariant(), contentType) switch
        {
            (".pdf", Pdf) => true,
            (".docx", Docx) => true,
            _ => false,
        };

    private static bool IsSha256(string value) => value.Length == 64 && value.All(char.IsAsciiHexDigit);

    private static bool HasSignature(byte[] content, string contentType) =>
        contentType == Pdf
            ? content.AsSpan().StartsWith("%PDF-"u8)
            : content.AsSpan().StartsWith("PK\u0003\u0004"u8);

    private static bool IsDuplicateUpload(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: "23505",
            ConstraintName: "ix_resume_versions_upload_id",
        };

    private static string BaseName(string fileName) => fileName.Split('/', '\\')[^1];

    private static string DisplayNameFrom(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(BaseName(fileName)).Trim();
        var displayName = name.Length > DocumentLimits.MaxNameLength
            ? name[..DocumentLimits.MaxNameLength]
            : name;

        return displayName.Length == 0 ? UntitledResume : displayName;
    }
}
