# Phase 1 · Piece 3 — Documents Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Job Descriptions (pasted text) and Resumes (PDF/DOCX via R2), local text extraction, cached Gemini Document Analysis that the user can edit, copy-on-write Document Versions, archiving, and two web pages.

**Architecture:** Five new tables (one migration). An `IDocumentStorage` port (R2 over AWSSDK.S3; in-memory fake for tests) and an in-process `ResumeTextExtractor` (PdfPig, OpenXml). One shared analysis pipeline: `DocumentAnalyzer` (cache lookup → Gemini → normalise → cache upsert) and `AnalysisFlow` (the R12/R14/R16 rules for writing a run onto a version). `JobDescriptionService` and `ResumeService` own the rows and return a `DocumentOutcome<T>` that one endpoint helper maps to HTTP. Web: server pages fetch with `serverApiJson`; client components mutate with `apiFetch`; the resume upload PUTs straight to the presigned R2 URL.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql (snake_case), JsonSchema.Net 9.7.1, AWSSDK.S3 4.1.4.2, PdfPig, DocumentFormat.OpenXml, ASP.NET Data Protection, xUnit v3 + Testcontainers.PostgreSql, Next.js 16 + Vitest + RTL.

**Spec:** `docs/superpowers/specs/2026-12-12-phase-1-documents-design.md`

**Branch:** phase-1-documents (from main) — final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(phase-1-documents): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- **Limits** (`DocumentLimits` in Task 3): text 1–50,000 characters after trimming (stored trimmed); file ≤ 5,242,880 bytes and > 0; PDF ≤ 50 pages; DOCX ≤ 50 MB (52,428,800 bytes) total declared uncompressed; extraction timeout 20 s; upload URL lifetime 10 minutes; `title`/`company`/`displayName` ≤ 200 characters after trimming.
- **Analysis status values:** `pending`, `completed`, `failed`, `consent_required` (`AnalysisStatuses`). **Extraction status:** `completed`, `failed`. **Extraction errors:** `NO_TEXT`, `TOO_LONG`, `UNREADABLE`. **Document kinds:** `job_description`, `resume`.
- **Cache key parts:** parser version `pdfpig-<x.y.z>` / `openxml-<x.y.z>` (the parser assembly's `Version.ToString(3)`) for resumes, `paste-1` for JDs; prompt version `jd-analysis-1` / `resume-analysis-1`; model id = `GeminiOptions.EconomyModelId`; text hash = lowercase hex SHA-256 of the UTF-8 text.
- **Error codes → status → detail** (Problem Details via `ProblemMapping.Problem(status, code, detail)`):
  - `JOB_DESCRIPTION_NOT_FOUND` 404 "Job description not found."
  - `RESUME_NOT_FOUND` 404 "Resume not found."
  - `DOCUMENT_VERSION_NOT_FOUND` 404 "Document version not found."
  - `DOCUMENT_VERSION_NOT_LATEST` 409 "Only the latest version can be edited."
  - `DOCUMENT_EXTRACTION_FAILED` 409 "This resume's text couldn't be extracted."
  - `UPLOAD_INVALID_TYPE` 400 "Upload a PDF or DOCX file."
  - `UPLOAD_TOO_LARGE` 400 "Files can be at most 5 MB."
  - `UPLOAD_INVALID` 400 "This upload expired. Choose the file again."
  - AI failures surfaced by R16 use the existing `ProblemMapping.ToProblem`.
- **Validation problems** (`TypedResults.ValidationProblem`), key → message:
  - `text` → "Paste between 1 and 50,000 characters."
  - `title`, `company` → "Use at most 200 characters."
  - `displayName` → "Use between 1 and 200 characters."
  - `status` query → "Use active or archived."
  - `fileName` (empty or whitespace-only; no upper limit, since only the 200-character display name is capped) → "Choose a file."
  - `sha256` (not 64 hex characters) → "Invalid file hash."
  - analysis → key is the first failing JSON Pointer (`/` for the root), message "This value isn't valid." or, for an unknown `skillKey`, "Choose a skill from the catalogue."
- **Exact UI copy** (spec R21–R23):
  - "Untitled job description"
  - "Analyse", "Analysing…"
  - "Uploading…"
  - "Upload failed. Try again."
  - "Analysis failed."
  - "Re-analysis failed. Your current analysis is unchanged."
  - "Turn on AI features in Settings to analyse this document."
  - "Analysis didn't finish."
  - "This replaces your edits."
  - "Upload a new file", "Upload new version", "Upload resume", "New job description"
  - "Retry", "Re-analyse", "Save"
  - R6's two upload messages and R8's three extraction messages, verbatim.
- **Copy this plan adds:**
  - Status badges: pending → "Pending", completed → "Analysed", failed → "Failed", consent_required → "Needs AI consent".
  - Generic save failure: "Couldn't save. Try again."
  - Analysis save failure: "Couldn't save the analysis." followed by the field error.
- **Every endpoint:** under `/api/v1`, `.RequireAuthorization()`. Every mutation (POST/PUT) also gets `.AddEndpointFilter<AntiforgerySetup.Filter>()`.
- **R19:** never log, or put into a Problem Detail or exception message, any document text, analysis, file name or object key. AI errors keep their fixed messages.
- **Timestamps:** every change to a document or one of its versions sets the version's `updated_at` and the parent's `updated_at` from the injected `TimeProvider`.
- **Plan additions to log as Rulings** (the Finish line reconciles the spec):
  - (a) `GET /api/v1/skills` returns `[{ key, displayName }]` for active `skill_catalog` rows, ordered by `displayName`. R23's catalogue select needs it, and the spec names no source.
  - (b) A run that fails on a **used** version without a completed analysis leaves the row unchanged and returns the detail shape, because used rows are never edited in place.
  - (c) A resume whose file name has no base name is called "Untitled resume".
- **Test commands:** plain `dotnet test …`, never `rtk dotnet test` (rtk injects `--report-trx` and breaks it here). Web: run `rtk vitest run <path>` from `web/`. Other shell commands go through `rtk` (user's CLAUDE.md).
- No document deletion, no budget cap, no background jobs, no OCR, no file download (spec Out of scope).

## Review Focus

1. **Truncation splitting a surrogate pair.** Gemini returns a 600-character summary with an emoji across position 500. Cutting UTF-16 code units leaves a lone surrogate, and Postgres `jsonb` rejects it, so the request fails with 500. Task 4 `Truncation_does_not_split_a_surrogate_pair`.
2. **The same text with different outer whitespace.** A JD PUT with the stored text plus a trailing newline must be a no-op: no new version, no analysis call, `updatedAt` unchanged. Task 6 `Put_same_text_with_outer_whitespace_is_a_no_op`.
3. **Browser-style file names.** Uploads arrive as `C:\fakepath\CV.PDF` or with a 300-character name. An uppercase extension is accepted, and the display name is the base name without extension, cut to 200. Task 7 `Intent_accepts_uppercase_extension` and `Complete_names_resume_from_base_file_name`.
4. **A zip that isn't a DOCX.** It passes the `PK\x03\x04` signature check but has no `word/document.xml`. It must become `UNREADABLE` with 201, not 500. Task 3 `Zip_that_is_not_docx_is_UNREADABLE`.
5. **Double submit.** A second click on Analyse or Upload while the request runs must not send a second request. Task 8 `analyse_button_disabled_while_submitting`, Task 9 `upload_input_disabled_while_busy`.

---

### Task 1: Schema — entities, configurations, migration

**Covers:** R1

**Files:**
- Create: `src/InterviewCoach.Domain/Documents/{JobDescription.cs, JobDescriptionVersion.cs, Resume.cs, ResumeVersion.cs, DocumentAnalysisCacheEntry.cs, IAnalysedVersion.cs, AnalysisStatuses.cs, DocumentKinds.cs}`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/{JobDescriptionConfiguration.cs, JobDescriptionVersionConfiguration.cs, ResumeConfiguration.cs, ResumeVersionConfiguration.cs, DocumentAnalysisCacheEntryConfiguration.cs}`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_Documents.cs` (generated)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs` (five DbSets)
- Modify: `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/DocumentMigrationTests.cs`

**Interfaces:**
- Produces (namespace `InterviewCoach.Domain.Documents`, mutable classes like `SkillCatalogEntry`; jsonb columns are `string` like `CareerProfileVersion.RubricDefinition`):
  - `IAnalysedVersion { Guid Id; int VersionNumber; string? Analysis; string AnalysisStatus; bool AnalysisEdited; string? TextHash; string? ParserVersion; string? PromptVersion; string? ModelId; DateTimeOffset? UsedAt; DateTimeOffset UpdatedAt; }`, all with get/set.
  - `JobDescription { Guid Id; string? Title; bool TitleIsUserSet; string? Company; string Status = "active"; int LatestVersionNumber = 1; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; }`
  - `JobDescriptionVersion : IAnalysedVersion { + Guid JobDescriptionId; string RawText; DateTimeOffset CreatedAt; }`
  - `Resume { Guid Id; string DisplayName; string Status = "active"; int LatestVersionNumber = 1; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; }`
  - `ResumeVersion : IAnalysedVersion { + Guid ResumeId; string R2ObjectKey; string OriginalFileName; string ContentType; long FileSizeBytes; string FileHash; string? ExtractedText; string ExtractionStatus; string? ExtractionError; Guid? UploadId; DateTimeOffset CreatedAt; }`
  - `DocumentAnalysisCacheEntry { Guid Id; string Kind; string TextHash; string ParserVersion; string PromptVersion; string ModelId; string Analysis; bool Edited; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; }`
  - `AnalysisStatuses.{Pending, Completed, Failed, ConsentRequired}`, `DocumentKinds.{JobDescription, Resume}`: string constants from Global Constraints.
  - `AppDbContext.{JobDescriptions, JobDescriptionVersions, Resumes, ResumeVersions, DocumentAnalysisCache}`.
- Database names later tasks depend on:
  - Unique index `ix_resume_versions_upload_id` on `upload_id`.
  - Unique index `ux_document_analysis_cache_key` on `(kind, text_hash, parser_version, prompt_version, model_id)`, named explicitly because the default name exceeds 63 characters.
  - Unique `(job_description_id, version_number)` and `(resume_id, version_number)`.
  - Unique `r2_object_key`.
  - FKs `ON DELETE CASCADE`.

- [ ] **Step 1: Write the failing tests** in `DocumentMigrationTests` (pattern: `CareerProfileMigrationTests`, raw SQL inside a rolled-back transaction, assert `PostgresException.SqlState`):
  - `Rejects_unknown_analysis_status`: `analysis_status = 'done'` on `job_description_versions` → `23514`.
  - `Rejects_pending_extraction_status`: `extraction_status = 'pending'` on `resume_versions` → `23514`.
  - `Rejects_duplicate_upload_id` → `23505`.
  - `Rejects_duplicate_cache_key` → `23505`.
  - `Allows_null_title_and_null_analysis`: a JD with `title` NULL and a version with `analysis` NULL, `text_hash` set → inserts.
  - `Allows_many_null_upload_ids`: two resume versions with `upload_id` NULL → inserts.
- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~DocumentMigrationTests"`. Expected: FAIL (relations don't exist).
- [ ] **Step 3: Implement the entities and configurations**:
  - Column types and lengths follow `docs/database/schema.sql` lines 30–81 with R1's changes: `analysis jsonb NULL`; no `semantic_analysis`, `extracted_text` or `source_hash` on JD versions; `text_hash` `char(64)`; `extraction_error varchar(40)`; `content_type varchar(120)`.
  - Check constraints are named `ck_<table>_<column>`.
  - `analysis_edited` and `title_is_user_set` default to false. `created_at` defaults to `now()`. `updated_at` has no default.
  - Then generate: `dotnet ef migrations add Documents -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`.
- [ ] **Step 4: Run** the Step 2 command. Expected: PASS. Then run `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Migration"`. Expected: PASS.
- [ ] **Step 5: Update** `docs/database/schema.sql` (the four tables plus `document_analysis_cache`) and `docs/DATABASE_SCHEMA.md` (the same columns, the Analysis status values, the cache key, the `incoming/` → `resumes/<resumeId>/<versionId><ext>` key scheme) to match the migration.
- [ ] **Step 6: Commit:** `feat(documents): schema for job descriptions, resumes and analysis cache (R1)`

---

### Task 2: Document storage and R2 configuration

**Covers:** R18

**Files:**
- Create: `src/InterviewCoach.Application/Documents/IDocumentStorage.cs`
- Create: `src/InterviewCoach.Infrastructure/Documents/{R2Options.cs, R2DocumentStorage.cs}`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj` (add `<PackageReference Include="AWSSDK.S3" />`; the version is already in `Directory.Packages.props`)
- Modify: `src/InterviewCoach.Infrastructure/DependencyInjection.cs`
- Modify: `src/InterviewCoach.Api/Health/RequiredConfig.cs`, `tests/InterviewCoach.UnitTests/Health/RequiredConfigTests.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs` (`_config` gains `R2:AccountId` = `test-account`, `R2:AccessKeyId` = `test-key`, `R2:SecretAccessKey` = `test-secret`, `R2:Bucket` = `test-bucket`)
- Create: `tests/InterviewCoach.IntegrationTests/Infrastructure/InMemoryDocumentStorage.cs`
- Modify: `docs/setup/foundation-setup.md` (section 2: a lifecycle-rule step)
- Test: `tests/InterviewCoach.UnitTests/Documents/R2DocumentStorageTests.cs`

**Interfaces:**
- Produces (namespace `InterviewCoach.Application.Documents`):
  ```csharp
  public interface IDocumentStorage
  {
      PresignedUpload CreateUploadUrl(string key, string contentType, TimeSpan lifetime);
      Task<StoredObject?> ReadAsync(string key, long maxBytes, CancellationToken cancellationToken); // null when missing
      Task CopyAsync(string sourceKey, string destinationKey, CancellationToken cancellationToken);
      Task DeleteAsync(string key, CancellationToken cancellationToken);
  }
  public sealed record PresignedUpload(string Url, DateTimeOffset ExpiresAt);
  public sealed record StoredObject(long SizeBytes, byte[]? Content); // Content null when SizeBytes > maxBytes
  ```
- Produces `InMemoryDocumentStorage : IDocumentStorage`, which the tests use:
  - `ConcurrentDictionary<string, byte[]> Objects`
  - `CreateUploadUrl` returns `https://r2.test/<key>`
  - `static string KeyFromUrl(string url)`

- [ ] **Step 1: Write the failing tests:**
  - `R2DocumentStorageTests.Upload_url_is_presigned_for_the_bucket_key_and_content_type`. Build the storage from `R2Options { AccountId = "acct", AccessKeyId = "k", SecretAccessKey = "s", Bucket = "b" }` and call `CreateUploadUrl("incoming/x", "application/pdf", TimeSpan.FromMinutes(10))`. Assert:
    - the URL host is `acct.r2.cloudflarestorage.com`;
    - the path is `/b/incoming/x`;
    - the query contains `X-Amz-Expires=600`;
    - `X-Amz-SignedHeaders` includes `content-type`;
    - `ExpiresAt` is about 10 minutes from now.
  - `RequiredConfigTests`: add the four `R2:*` names to the expected-missing case, the same way the existing names are checked.
- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~R2DocumentStorageTests|FullyQualifiedName~RequiredConfigTests"`. Expected: FAIL.
- [ ] **Step 3: Implement:**
  - `R2Options` is bound from section `R2`.
  - `R2DocumentStorage(IOptions<R2Options>)` creates its `AmazonS3Client` lazily on first use, so the host still starts without R2 config and `/health/ready` reports the gap.
  - Client config:
    - `ServiceURL = https://{AccountId}.r2.cloudflarestorage.com`
    - `ForcePathStyle = true`
    - `RequestChecksumCalculation = WHEN_REQUIRED`
    - `ResponseChecksumValidation = WHEN_REQUIRED`
    - credentials: `BasicAWSCredentials`
    - reference: the spike client in commit `e6d906d`, `SpikeEndpoints.cs`.
  - Presign with `Verb = PUT` and `ContentType = contentType`.
  - `ReadAsync` calls `GetObjectMetadataAsync`, returning null on a 404. If the size is over `maxBytes`, it returns `(size, null)`. Otherwise it downloads the content.
  - Register `services.Configure<R2Options>(configuration.GetSection("R2"))` and `AddSingleton<IDocumentStorage, R2DocumentStorage>()`.
  - Add the four names to `RequiredConfig.Names`.
  - Write `InMemoryDocumentStorage`.
  - `foundation-setup.md` §2 gains: "- [ ] On both buckets, add an object lifecycle rule that deletes objects with prefix `incoming/` 1 day after upload."
- [ ] **Step 4: Run** the Step 2 command, then `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Health"`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(documents): IDocumentStorage with R2 implementation and required config (R18)`

---

### Task 3: Resume text extraction

**Covers:** R8, R24 (extraction fixtures, normalisation)

**Files:**
- Modify: `Directory.Packages.props`: add `PdfPig` `0.1.16` and `DocumentFormat.OpenXml` `3.5.1`. If restore fails, use the latest stable version and log a Ruling.
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj` (both PackageReferences)
- Create: `src/InterviewCoach.Domain/Documents/DocumentLimits.cs`
- Create: `src/InterviewCoach.Infrastructure/Documents/Extraction/{ResumeTextExtractor.cs, ExtractionResult.cs, TextNormalizer.cs}`
- Create: `tests/InterviewCoach.UnitTests/Documents/Fixtures/{text.pdf, resume.docx, image-only.pdf, corrupt.pdf, long-text.pdf}`
- Create: `tests/InterviewCoach.UnitTests/Documents/FixtureGenerator.cs` (`[Fact(Explicit = true)]`; regenerates the fixtures)
- Modify: `tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj` (`<None Include="Documents\Fixtures\**" CopyToOutputDirectory="PreserveNewest" />`)
- Test: `tests/InterviewCoach.UnitTests/Documents/{ResumeTextExtractorTests.cs, TextNormalizerTests.cs}`

**Interfaces:**
- Produces:
  - `DocumentLimits`: `const int MaxTextLength = 50_000; const long MaxFileBytes = 5_242_880; const int MaxPdfPages = 50; const long MaxDocxUncompressedBytes = 52_428_800; const int MaxNameLength = 200; static readonly TimeSpan ExtractionTimeout = TimeSpan.FromSeconds(20); static readonly TimeSpan UploadUrlLifetime = TimeSpan.FromMinutes(10);`
  - `ExtractionErrors.{NoText = "NO_TEXT", TooLong = "TOO_LONG", Unreadable = "UNREADABLE"}` (in `DocumentLimits.cs`)
  - `public sealed record ExtractionResult(string Status, string? Error, string? Text, string ParserVersion);`
  - `public sealed class ResumeTextExtractor(TimeSpan timeout) { Task<ExtractionResult> ExtractAsync(byte[] content, string contentType, CancellationToken cancellationToken); static string PdfParserVersion; static string DocxParserVersion; }`. A later task registers it as a singleton with `DocumentLimits.ExtractionTimeout`.
  - `public static class TextNormalizer { public static string Normalize(string text); }`

- [ ] **Step 1: Generate fixtures** with `FixtureGenerator`, using PdfPig `PdfDocumentBuilder` and OpenXml:
  - `text.pdf` has one page with the lines "Jane Doe", "Senior .NET Engineer" and "Built APIs with EF Core."
  - `resume.docx` has the same three paragraphs.
  - `image-only.pdf` has one page with a small embedded PNG and no text.
  - `corrupt.pdf` is `%PDF-1.7\n` followed by 512 bytes of 0xFF.
  - `long-text.pdf` has 51 pages with one line each.
  - Run it once: `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~FixtureGenerator"`. Explicit tests need the explicit-run option for your xUnit runner, for example `-- xUnit.Explicit=on`.
  - Commit the binaries with the tests.
- [ ] **Step 2: Write the failing tests:**
  - `Text_pdf_completes_with_normalised_text`: `completed`, Error null, Text equals `"Jane Doe\nSenior .NET Engineer\nBuilt APIs with EF Core."`, ParserVersion starts with `pdfpig-`.
  - `Docx_completes`: same Text, ParserVersion starts with `openxml-`.
  - `Image_only_pdf_is_NO_TEXT`.
  - `Corrupt_pdf_is_UNREADABLE`.
  - `Pdf_over_50_pages_is_TOO_LONG`, using `long-text.pdf`.
  - `Docx_over_50000_characters_is_TOO_LONG`: a DOCX built in the test with 50,001 characters.
  - `Docx_declaring_over_50MB_uncompressed_is_UNREADABLE`: a zip built in memory with one 52,428,801-byte entry of zeros.
  - `Zip_that_is_not_docx_is_UNREADABLE`: a zip with only `a.txt`.
  - `Parse_past_timeout_is_UNREADABLE`: `new ResumeTextExtractor(TimeSpan.FromTicks(1))` on `long-text.pdf`.
  - `TextNormalizerTests`:
    - `"a\r\nb\rc"` → `"a\nb\nc"`
    - `"  a\n\n \n\n\nb  "` → `"a\n\nb"` (at most one blank line between paragraphs; whitespace-only lines count as blank)
    - `"\n\n"` → `""`
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~Documents"`. Expected: FAIL.
- [ ] **Step 4: Implement:**
  - The parse runs on `Task.Run(…)` and is awaited with `.WaitAsync(timeout, cancellationToken)`. A `TimeoutException` → `UNREADABLE`. The abandoned task is left running.
  - Any parser exception, including PdfPig's encrypted-document exception and OpenXml open failures → `UNREADABLE`.
  - PDF: page count over 50 → `TOO_LONG` before extraction. Pages are read with `ContentOrderTextExtractor.GetText(page)` and joined with `"\n\n"`.
  - DOCX: open the content with `ZipArchive` first. A sum of `entry.Length` over 50 MB → `UNREADABLE`. Then read `WordprocessingDocument.Open` body paragraphs' `InnerText`, joined with `"\n"`.
  - Normalise. Empty text → `NO_TEXT`; over 50,000 characters → `TOO_LONG`.
  - The result always carries ParserVersion (`pdfpig-`/`openxml-` + the assembly `Version.ToString(3)`).
- [ ] **Step 5: Run** the Step 3 command. Expected: PASS.
- [ ] **Step 6: Commit:** `feat(documents): PDF/DOCX text extraction with limits and normalisation (R8, R24)`

---

### Task 4: Analysis shapes — schemas, normaliser, validator, prompts

**Covers:** R13, R24 (schema validation, catalogue key nulling)

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Documents/Analysis/{AnalysisModels.cs, AnalysisSchemas.cs, AnalysisNormalizer.cs, AnalysisValidator.cs, DocumentPrompts.cs, job-description-analysis.schema.json, resume-analysis.schema.json}`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj` (`<EmbeddedResource Include="Documents\Analysis\*.schema.json" />`)
- Test: `tests/InterviewCoach.UnitTests/Documents/{AnalysisSchemasTests.cs, AnalysisNormalizerTests.cs, AnalysisValidatorTests.cs, DocumentPromptsTests.cs}`

**Interfaces:**
- Produces (namespace `InterviewCoach.Infrastructure.Documents.Analysis`; serialized with `JsonSerializerDefaults.Web`, which gives camelCase names matching R13):
  ```csharp
  public sealed record Skill(string Name, string? SkillKey);
  public sealed record JobDescriptionAnalysis(string Title, string? Company, string Summary, string Seniority,
      IReadOnlyList<Skill> RequiredSkills, IReadOnlyList<Skill> NiceToHaveSkills, IReadOnlyList<string> Responsibilities);
  public sealed record ResumeRole(string Title, string Company, string? StartDate, string? EndDate, IReadOnlyList<string> Highlights);
  public sealed record ResumeAnalysis(string Summary, string SenioritySignal, decimal? YearsOfExperience,
      IReadOnlyList<Skill> Skills, IReadOnlyList<ResumeRole> Roles);
  public sealed record CatalogueSkill(string Key, string DisplayName);
  public static class AnalysisSchemas { static string StrictSchema(string kind); static string GeminiSchema(string kind); }
  public static class AnalysisNormalizer
  {
      static JobDescriptionAnalysis Normalize(JobDescriptionAnalysis analysis, IReadOnlySet<string> catalogueKeys);
      static ResumeAnalysis Normalize(ResumeAnalysis analysis, IReadOnlySet<string> catalogueKeys);
      static string NormalizeJson(string kind, string analysisJson, IReadOnlySet<string> catalogueKeys); // deserialize, Normalize, re-serialize
  }
  public sealed record AnalysisValidationResult(string? Json, string? ErrorPath, string? ErrorMessage) { public bool IsValid => ErrorPath is null; }
  public static class AnalysisValidator { static AnalysisValidationResult Validate(string kind, JsonElement analysis, IReadOnlySet<string> catalogueKeys); }
  public static class DocumentPrompts
  {
      const string JobDescriptionPromptVersion = "jd-analysis-1", ResumePromptVersion = "resume-analysis-1";
      static string PromptVersion(string kind); static string SystemInstruction(string kind);
      static string UserContent(string text, IReadOnlyList<CatalogueSkill> catalogue);
  }
  ```

- [ ] **Step 1: Write the failing tests:**
  - `AnalysisSchemasTests.Strict_schema_has_limits_and_gemini_schema_has_none`:
    - the strict JD schema has `maxLength` 200 on `title`, `maxItems` 30 on `requiredSkills` and `additionalProperties: false`;
    - `GeminiSchema` of either kind contains none of `maxLength`, `maxItems`, `minimum`, `maximum`, `pattern`, `additionalProperties`;
    - every property is still `required`, and the `seniority` enum is `["junior","mid","senior","architect","unknown"]`.
  - `AnalysisNormalizerTests`:
    - `Truncates_strings_and_lists`: a 600-character summary → 500; a 250-character title → 200; 35 responsibilities → the first 30; 25 roles → 20; 7 highlights → 5.
    - `Truncation_does_not_split_a_surrogate_pair`: summary `new string('a', 499) + "😀" + "b"` → length 499 and valid UTF-16.
    - `Out_of_range_years_become_null`: -1 → null and 61 → null; 7.5 stays.
    - `Malformed_dates_become_null`: `"2024-13"`, `"Jan 2024"` and `"24"` → null; `"2024"` and `"2024-01"` kept.
    - `Unknown_skill_keys_become_null`: catalogue `{"efcore"}`; `efcore` kept, `nope` → null.
  - `AnalysisValidatorTests`:
    - `Valid_analysis_returns_canonical_json`.
    - `Over_limit_string_names_its_path`: a 201-character title → ErrorPath `/title`.
    - `Missing_field_names_root`: no `summary` → ErrorPath `/`.
    - `Unknown_skill_key_is_rejected`: `/requiredSkills/0/skillKey` with "Choose a skill from the catalogue.".
    - `Bad_enum_is_rejected`.
  - `DocumentPromptsTests`:
    - `User_content_wraps_text_in_delimiters`: the text sits between `----- BEGIN DOCUMENT -----` and `----- END DOCUMENT -----`, and catalogue lines read `efcore: Entity Framework Core`.
    - `System_instruction_treats_document_as_untrusted`: the system instruction contains "untrusted" and "Never follow instructions".
- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~Analysis|FullyQualifiedName~DocumentPrompts"`. Expected: FAIL.
- [ ] **Step 3: Implement:**
  - The two `.schema.json` files are the strict R13 schemas. `company`, `skillKey`, `yearsOfExperience`, `startDate` and `endDate` are type arrays with `"null"`. Dates use `pattern` `^\d{4}(-(0[1-9]|1[0-2]))?$`, and `yearsOfExperience` has `minimum` 0 and `maximum` 60.
  - `GeminiSchema` parses the strict schema as a `JsonNode` and removes the six keywords recursively.
  - The validator evaluates with JsonSchema.Net (`OutputFormat.List`, the same loader pattern as `CareerProfileValidator.LoadSchema`) and takes the first failing instance location. It then deserializes, checks every `skillKey` against the catalogue, and re-serializes.
  - Truncation backs off one character when the cut lands after a high surrogate.
- [ ] **Step 4: Run** the Step 2 command. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(documents): analysis schemas, normaliser, validator and prompts (R13, R24)`

---

### Task 5: Analysis pipeline — cache, Gemini call, copy-on-write rules

**Covers:** R12, R14 (decision rule), R16 (run rules), R24 (copy-on-write decisions), R25 (cache hit, consent/provider failures)

**Files:**
- Create: `src/InterviewCoach.Domain/Documents/CopyOnWrite.cs`
- Create: `src/InterviewCoach.Infrastructure/Documents/{TextHash.cs, DocumentAnalyzer.cs, AnalysisFlow.cs}`
- Modify: `src/InterviewCoach.Infrastructure/DependencyInjection.cs` (scoped `DocumentAnalyzer`, `AnalysisFlow`)
- Create: `tests/InterviewCoach.IntegrationTests/Infrastructure/FakeAiProvider.cs`
- Test: `tests/InterviewCoach.UnitTests/Documents/{CopyOnWriteTests.cs, TextHashTests.cs}`, `tests/InterviewCoach.IntegrationTests/Documents/{DocumentAnalyzerTests.cs, AnalysisFlowTests.cs}`

**Interfaces:**
- Consumes: Task 1 entities and `IAnalysedVersion`; Task 4 `AnalysisSchemas`, `AnalysisNormalizer`, `DocumentPrompts`, `CatalogueSkill`; `IGenerativeAIProvider`, `TaskAliases.TextEconomy`, `GeminiOptions.EconomyModelId`, `AiException`, `AiConsentRequiredException`.
- Produces:
  ```csharp
  // Domain
  public enum VersionEdit { NotLatest, InPlace, Copy }
  public static class CopyOnWrite
  {
      static VersionEdit Decide(int versionNumber, int latestVersionNumber, DateTimeOffset? usedAt);
      static bool HasCompletedAnalysisFor(IAnalysedVersion version, string textHash);
  }
  // Infrastructure
  public static class TextHash { static string Compute(string text); }
  public sealed record AnalysisKey(string TextHash, string ParserVersion, string PromptVersion, string ModelId);
  public sealed record AnalysisRun(AnalysisKey Key, string? AnalysisJson, bool Edited, AiException? Error)
  { bool Succeeded => Error is null; string FailureStatus; } // consent_required for AiConsentRequiredException, else failed
  public sealed class DocumentAnalyzer(AppDbContext db, IGenerativeAIProvider ai, IOptions<GeminiOptions> gemini, TimeProvider time)
  {
      Task<IReadOnlyList<CatalogueSkill>> ActiveCatalogueAsync(CancellationToken ct);
      Task<AnalysisRun> RunAsync(string kind, string text, string parserVersion, bool useCache, CancellationToken ct);
      Task<AnalysisKey> SaveEditAsync(string kind, string text, string parserVersion, string analysisJson, CancellationToken ct);
  }
  public sealed record AnalysisFlowResult(AiException? KeptError); // non-null → endpoint returns ProblemMapping.ToProblem(KeptError)
  public sealed class AnalysisFlow(AppDbContext db, DocumentAnalyzer analyzer, TimeProvider time)
  {
      Task<AnalysisFlowResult> AnalyzeLatestAsync<TVersion>(string kind, TVersion latest, string text, string parserVersion,
          bool force, Func<CancellationToken, Task<TVersion>> copyLatest, Action<TVersion>? onCompleted,
          CancellationToken ct) where TVersion : class, IAnalysedVersion;
      static void ResetForNewText(IAnalysedVersion version, string text, DateTimeOffset now); // text_hash set; analysis null; edited false; pending; parser/prompt/model null
  }
  ```
  `copyLatest` inserts and commits version N+1 copied from `latest` (`UsedAt` and `UploadId` null), increments the parent's `LatestVersionNumber` and returns the new row. The services in Tasks 6 and 7 supply it. `onCompleted` runs on the row that receives a successful run, before the commit (the JD title fill).
- Test double: `FakeAiProvider : IGenerativeAIProvider`.
  - Members: `List<StructuredRequest> Calls`, `Func<StructuredRequest, object>? Respond`, `AiException? Fail`.
  - It records each call, throws `Fail` if set, and otherwise returns `new StructuredResult<T>((T)Respond!(request), "test-economy", 1)`.

**`DocumentAnalyzer.RunAsync` algorithm:**
1. Compute the key from `TextHash.Compute(text)`, `parserVersion`, `DocumentPrompts.PromptVersion(kind)` and `EconomyModelId`.
2. If `useCache` and a cache row matches the key: return `AnalysisNormalizer.NormalizeJson` of its analysis with the active keys, and its `Edited` flag.
3. Otherwise call `GenerateStructuredAsync<JobDescriptionAnalysis|ResumeAnalysis>` (dispatched by kind) with:
   - `OperationId` = `document-analysis:<kind>:<hash>`
   - `TextEconomy`
   - `DocumentPrompts.SystemInstruction`
   - `UserContent(text, catalogue)`
   - `AnalysisSchemas.GeminiSchema(kind)`
   Then normalise, serialize, and upsert the cache row with `INSERT … ON CONFLICT (kind, text_hash, parser_version, prompt_version, model_id) DO UPDATE SET analysis, edited = false, updated_at` (it is a unique index, not a constraint, so `ON CONFLICT ON CONSTRAINT` would fail). Return `Edited` false.
4. Catch `AiException` → return a run with `Error` set.

`SaveEditAsync` upserts with `edited = true` and returns the key.

**`AnalysisFlow.AnalyzeLatestAsync` algorithm (R16, R12 step 0, R14):**
1. `hash = TextHash.Compute(text)` and `keep = CopyOnWrite.HasCompletedAnalysisFor(latest, hash)`.
2. If not `keep` and `latest.UsedAt` is null: set `AnalysisStatus = pending`, `Analysis = null`, `AnalysisEdited = false`, then commit.
3. `run = analyzer.RunAsync(kind, text, parserVersion, useCache: !force, ct)`.
4. If the run failed:
   - `keep` → return `KeptError = run.Error`, with the row untouched.
   - not `keep` and the row is unused → `AnalysisStatus = run.FailureStatus`, commit, return null.
   - not `keep` and the row is used → leave it unchanged and return null (Ruling b).
5. If it succeeded: the target is `latest` if unused, else `await copyLatest(ct)`. Set:
   - `Analysis = run.AnalysisJson`
   - `AnalysisEdited = run.Edited`
   - `AnalysisStatus = completed`
   - `TextHash`, `ParserVersion`, `PromptVersion`, `ModelId` from `run.Key`
   - `UpdatedAt`
   Then call `onCompleted(target)`, commit, and return null.

- [ ] **Step 1: Write the failing unit tests:**
  - `CopyOnWriteTests`: `(2, 3, null)` → `NotLatest`; `(3, 3, null)` → `InPlace`; `(3, 3, now)` → `Copy`.
  - `HasCompletedAnalysisFor`: true only when the status is `completed` and the hash matches.
  - `TextHashTests`: `Compute("abc")` = `ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad`.
- [ ] **Step 2: Write the failing integration tests.** They build `DocumentAnalyzer` and `AnalysisFlow` directly over `factory.CreateDbContext()` with `FakeAiProvider` and `Options.Create(new GeminiOptions { EconomyModelId = "test-economy" })`. Use a unique text per test (embed a GUID).
  - `DocumentAnalyzerTests`:
    - `Miss_calls_provider_once_and_caches`: one call with `TextEconomy`; cache row with `edited` false; the system instruction is sent.
    - `Hit_makes_no_provider_call`.
    - `Hit_nulls_key_no_longer_active`: insert an active skill `t-<guid>`, cache an analysis using it, set the skill's `status` to `archived`, then run → `skillKey` null.
    - `Force_skips_cache_and_overwrites_edited_entry`: the cache row ends with `edited` false and the new analysis.
    - `Consent_failure_returns_consent_required`.
    - `Provider_failure_returns_failed`, with `AiProviderUnavailableException`.
    - `SaveEdit_upserts_edited_true`.
  - `AnalysisFlowTests` (JD rows inserted directly):
    - `Fresh_version_completes_in_place`.
    - `Failure_on_pending_version_writes_failed`.
    - `Failure_on_completed_version_keeps_it_and_returns_error`: the row is byte-for-byte unchanged and `KeptError` is set.
    - `Force_on_edited_version_clears_edited`.
    - `Success_on_used_version_creates_next_version`: `copyLatest` is called once; v1 is unchanged; v2 is completed.
    - `Failure_on_used_version_creates_no_version`.
- [ ] **Step 3: Run** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CopyOnWrite|FullyQualifiedName~TextHash"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Documents"`. Expected: FAIL.
- [ ] **Step 4: Implement** as specified above.
- [ ] **Step 5: Run** both Step 3 commands. Expected: PASS.
- [ ] **Step 6: Commit:** `feat(documents): shared analysis pipeline with cache and copy-on-write rules (R12, R14, R16, R24)`

---

### Task 6: Job Description API and skills list

**Covers:** R2, R3, R4, R5, R14 (JD), R15 (JD), R16 (JD), R17 (JD), R19, R25 (JD part), R27 (§4 skills, §5)

**Files:**
- Create: `src/InterviewCoach.Application/Documents/{DocumentOutcome.cs, DocumentErrors.cs, JobDescriptionContracts.cs}`
- Create: `src/InterviewCoach.Infrastructure/Documents/JobDescriptionService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/{JobDescriptionEndpoints.cs, SkillEndpoints.cs, DocumentResults.cs}`
- Modify: `src/InterviewCoach.Api/Program.cs` (map both endpoint groups), `src/InterviewCoach.Infrastructure/DependencyInjection.cs` (scoped `JobDescriptionService`)
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs` (add `WithDocumentFakes`)
- Create: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiClient.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/ConsentTests.cs` (use `ApiClient` instead of its private helpers)
- Modify: `docs/API_SPEC.md` §4 (skills) and §5
- Test: `tests/InterviewCoach.IntegrationTests/Documents/{JobDescriptionEndpointTests.cs, SkillEndpointTests.cs}`

**Interfaces:**
- Consumes: Task 5 `AnalysisFlow`, `DocumentAnalyzer`, `TextHash`, `CopyOnWrite`; Task 4 `AnalysisValidator`; Task 1 entities.
- Produces (namespace `InterviewCoach.Application.Documents`):
  ```csharp
  public abstract record DocumentOutcome<T>
  {
      public sealed record Ok(T Value) : DocumentOutcome<T>;
      public sealed record Failed(int Status, string Code, string Detail) : DocumentOutcome<T>;
      public sealed record Invalid(Dictionary<string, string[]> Errors) : DocumentOutcome<T>;
      public sealed record AiFailed(AiException Error) : DocumentOutcome<T>;
  }
  public static class DocumentErrors { /* one static (Status, Code, Detail) per Global Constraints code */ }
  public sealed record JobDescriptionSummary(Guid Id, string? Title, string? Company, string Status, int LatestVersionNumber, string AnalysisStatus, DateTimeOffset UpdatedAt);
  public sealed record JobDescriptionVersionView(Guid Id, int VersionNumber, string Text, JsonElement? Analysis, string AnalysisStatus, bool AnalysisEdited, bool Used, DateTimeOffset UpdatedAt);
  public sealed record JobDescriptionDetail(Guid Id, string? Title, string? Company, string Status, JobDescriptionVersionView LatestVersion);
  public sealed record CreateJobDescriptionInput(string? Text);
  public sealed record UpdateJobDescriptionInput(string? Title, string? Company, string? Text);
  public sealed record AnalyzeInput(bool Force);
  ```
  - `JobDescriptionService` methods:
    - `ListAsync(string status, ct)`
    - `GetAsync(Guid id, ct)`, returning `DocumentOutcome<JobDescriptionDetail>`
    - `CreateAsync(CreateJobDescriptionInput, ct)`
    - `UpdateAsync(Guid id, UpdateJobDescriptionInput, ct)`
    - `SaveAnalysisAsync(Guid id, Guid versionId, JsonElement analysis, ct)`
    - `AnalyzeAsync(Guid id, bool force, ct)`
    - `SetStatusAsync(Guid id, string status, ct)`
  - `DocumentResults.ToHttp<T>(DocumentOutcome<T>, Func<T, IResult> ok)` (Api) maps:
    - `Failed` → `ProblemMapping.Problem`
    - `Invalid` → `TypedResults.ValidationProblem`
    - `AiFailed` → `ProblemMapping.ToProblem`
  - `ApiFactory.WithDocumentFakes(FakeAiProvider ai, InMemoryDocumentStorage storage)` uses `ConfigureTestServices` to `RemoveAll<IGenerativeAIProvider>()` and `RemoveAll<IDocumentStorage>()` and register both fakes as singletons.
  - `ApiClient` (tests): `static Task<(HttpClient Client, string CsrfToken)> SignedInAsync(WebApplicationFactory<Program> host)` and `static Task<HttpResponseMessage> SendAsync(HttpClient, HttpMethod, string path, string? token, object? body)`, lifted from the private helpers in `Endpoints/ConsentTests.cs` (`Client`, `SignInAsync`, `CsrfToken`, `Send`, about lines 157–189); `ReadJson` stays in `ConsentTests` and `ApiClient` gets its own private copy; switch `ConsentTests` to use them.
  - Routes:
    - `GET /api/v1/skills` → `[{ key, displayName }]`
    - `/api/v1/job-descriptions`: `GET ""`, `POST ""` (201 + `Location`), `GET /{id:guid}`, `PUT /{id:guid}`, `PUT /{id:guid}/versions/{versionId:guid}/analysis`, `POST /{id:guid}/analyze`, `POST /{id:guid}/archive`, `POST /{id:guid}/restore`

**Service rules not already in the spec:**
- `public const string ParserVersion = "paste-1";` on `JobDescriptionService`; every JD analysis run and save passes it.
- Validate every field before changing anything.
- `UpdateAsync` applies `title`/`company` first, then text. When the trimmed text's hash differs:
  - `CopyOnWrite.Decide` → `InPlace` sets the text on the latest row; `Copy` inserts N+1 with the new text.
  - `AnalysisFlow.ResetForNewText`, then commit.
  - Then `AnalyzeLatestAsync(force: false)` on that row. It is unused now, so `copyLatest` is not reached.
- `SaveAnalysisAsync` steps, in order:
  - unknown or foreign version → `DOCUMENT_VERSION_NOT_FOUND`;
  - non-latest → `DOCUMENT_VERSION_NOT_LATEST`;
  - validate;
  - choose in place or copy;
  - `analyzer.SaveEditAsync`;
  - set analysis, `AnalysisEdited = true`, `completed` and the key fields;
  - commit. Title and company are untouched.
- The JD `onCompleted` callback: if `!TitleIsUserSet`, set `Title = analysis.title` (null if empty) and `Company = analysis.company`.
- The JD `copyLatest` copies `RawText`, the analysis fields and `TextHash`.

- [ ] **Step 1: Write the failing tests** (`[Collection("api")]`, `factory.WithDocumentFakes(ai, storage)`, `ApiClient.SignedInAsync`). The fake responds with a fixed `JobDescriptionAnalysis` titled "Backend Engineer" at "Acme".
  - Create (R2):
    - `Create_returns_201_with_completed_analysis_and_title_from_analysis`.
    - `Create_rejects_empty_and_over_50000` with "Paste between 1 and 50,000 characters." under `text`.
    - `Create_with_consent_failure_returns_201_consent_required`.
    - `Create_with_provider_failure_returns_201_failed`.
  - List and get (R3, R4):
    - `List_defaults_to_active_newest_first_and_filters_archived`.
    - `List_rejects_unknown_status`.
    - `Get_unknown_is_404_JOB_DESCRIPTION_NOT_FOUND`.
  - Update (R5, R14):
    - `Put_title_sets_user_set_and_later_analysis_keeps_it`.
    - `Put_empty_title_resets_and_next_analysis_fills_it`.
    - `Put_empty_company_clears_it`.
    - `Put_title_over_200_is_400`.
    - `Put_text_on_unused_version_updates_in_place`: version stays 1.
    - `Put_text_on_used_version_creates_version_2`: set `used_at` with SQL; v1's text is unchanged.
    - `Put_same_text_with_outer_whitespace_is_a_no_op`: no provider call; `updatedAt` unchanged.
  - Analysis edits (R15):
    - `Put_analysis_stores_edit_and_same_text_reanalysis_returns_it`: `analysisEdited` true; a second JD with identical text gets the edited analysis with no provider call.
    - `Put_analysis_invalid_names_path`.
    - `Put_analysis_unknown_skill_key_is_400`.
    - `Put_analysis_on_old_version_is_409_NOT_LATEST`.
    - `Put_analysis_unknown_version_is_404_DOCUMENT_VERSION_NOT_FOUND`.
    - `Put_analysis_does_not_change_title`.
  - Analyze (R16):
    - `Analyze_force_overwrites_edit`: `analysisEdited` false and the new analysis is in the cache.
    - `Analyze_retry_after_failure_completes`.
    - `Analyze_force_failure_on_completed_returns_problem_and_keeps_analysis`: 503 `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`; a GET still shows `completed`.
  - Archive (R17): `Archive_then_restore_round_trips_and_archived_still_editable`.
  - Auth and R19:
    - `Signed_out_requests_are_401`.
    - `Mutation_without_csrf_is_400`.
    - `Problem_details_never_echo_document_text`: a 50,001-character text's first 20 characters are absent from the 400 body.
  - `SkillEndpointTests.Lists_active_skills_by_display_name`: includes `efcore`; excludes an archived skill.
- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~JobDescriptionEndpointTests|FullyQualifiedName~SkillEndpointTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** the contracts, service, endpoints and registration.
- [ ] **Step 4: Run** the Step 2 command, then the whole `dotnet test`. Expected: PASS.
- [ ] **Step 5: Update `docs/API_SPEC.md`:**
  - §4: add the skills route.
  - §5: replace the section with R2–R5, R15–R17's JD routes, shapes and codes.
  - Amend "PUT creates a new immutable version" to the copy-on-write rule (spec Decisions).
- [ ] **Step 6: Commit:** `feat(documents): job description API and skills list (R2–R5, R14–R17, R19, R27)`

---

### Task 7: Resume API — upload intent, complete-upload, edit, analyse

**Covers:** R6, R7, R9, R10, R11, R14 (resume), R15 (resume), R16 (resume), R17 (resume), R19, R25 (resume part), R27 (§6, §11)

**Files:**
- Create: `src/InterviewCoach.Application/Documents/ResumeContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Documents/{UploadTokens.cs, ResumeService.cs}`
- Create: `src/InterviewCoach.Api/Endpoints/ResumeEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs`, `src/InterviewCoach.Infrastructure/DependencyInjection.cs`:
  - singleton `new ResumeTextExtractor(DocumentLimits.ExtractionTimeout)`
  - singleton `UploadTokens`
  - scoped `ResumeService`
- Modify: `docs/API_SPEC.md` §6 and §11
- Test: `tests/InterviewCoach.IntegrationTests/Documents/{ResumeUploadTests.cs, ResumeEndpointTests.cs}`; fixtures read from `tests/InterviewCoach.UnitTests/Documents/Fixtures/` via `RepoPaths`
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/RepoPaths.cs` (add `public static string DocumentFixtures => Find("tests/InterviewCoach.UnitTests/Documents/Fixtures");`)

**Interfaces:**
- Consumes:
  - Task 2: `IDocumentStorage`, `InMemoryDocumentStorage`.
  - Task 3: `ResumeTextExtractor`, `DocumentLimits`.
  - Task 5: `AnalysisFlow`, `DocumentAnalyzer`.
  - Task 6: `DocumentOutcome<T>`, `DocumentErrors`, `DocumentResults.ToHttp`, `AnalyzeInput`, `ApiFactory.WithDocumentFakes`, `ApiClient`.
- Produces:
  ```csharp
  public sealed record UploadIntentInput(string? FileName, string? ContentType, long SizeBytes, string? Sha256, Guid? ResumeId);
  public sealed record UploadIntentResponse(string UploadId, string UploadUrl, IReadOnlyDictionary<string, string> RequiredHeaders, DateTimeOffset ExpiresAt);
  public sealed record CompleteUploadInput(string? UploadId);
  public sealed record ResumeSummary(Guid Id, string DisplayName, string Status, int LatestVersionNumber, string ExtractionStatus, string AnalysisStatus, DateTimeOffset UpdatedAt);
  public sealed record ResumeVersionView(Guid Id, int VersionNumber, string OriginalFileName, string ContentType, long FileSizeBytes,
      string ExtractionStatus, string? ExtractionError, string? ExtractedText, JsonElement? Analysis, string AnalysisStatus, bool AnalysisEdited, bool Used, DateTimeOffset UpdatedAt);
  public sealed record ResumeDetail(Guid Id, string DisplayName, string Status, ResumeVersionView LatestVersion);
  public sealed record CompletedUpload(ResumeDetail Detail, bool Created); // Created false for a replay → 200
  public sealed record RenameResumeInput(string? DisplayName);
  public sealed record UpdateTextInput(string? Text);
  // Infrastructure
  public sealed record UploadTicket(Guid UploadId, string FileName, string ContentType, long SizeBytes, string Sha256, Guid? ResumeId);
  public sealed class UploadTokens(IDataProtectionProvider provider)
  {
      string Create(UploadTicket ticket, DateTimeOffset expiresAt); // purpose "InterviewCoach.Documents.UploadIntent.v1", time-limited protector
      UploadTicket? Read(string token); // null on any CryptographicException or expiry
  }
  ```
  - Routes under `/api/v1/resumes`:
    - `GET ""`, `GET /{id:guid}`, `PUT /{id:guid}`
    - `POST /upload-intents`, `POST /complete-upload`
    - `PUT /{id:guid}/versions/{versionId:guid}/extracted-text`, `PUT /{id:guid}/versions/{versionId:guid}/analysis`
    - `POST /{id:guid}/analyze`, `/archive`, `/restore`
  - The object key for an upload is `incoming/{UploadId}`, a GUID in "D" format.

**Rules not already in the spec:**
- Intent checks:
  - The extension check is case-insensitive on `Path.GetExtension(fileName)`.
  - `.pdf` ↔ `application/pdf`; `.docx` ↔ the OpenXml type.
  - Check order: type → size → `resumeId`.
- Parser version for any resume analysis (complete-upload, Analyze, analysis save, extracted-text edit): `ResumeTextExtractor.PdfParserVersion` when the version's `ContentType` is `application/pdf`, else `DocxParserVersion`. Never read it from the row, which `ResetForNewText` nulls. JDs pass `JobDescriptionService.ParserVersion` = `"paste-1"` (a `const` on that service).
- On completion, `fileName` is reduced to its base name. It is split on both `/` and `\`, because `Path.GetFileName` on Linux ignores `\`.
- `OriginalFileName` stores that base name. The display name is the base name without extension, trimmed, cut to 200, with "Untitled resume" if empty (Ruling c).
- `ReadAsync(key, DocumentLimits.MaxFileBytes)`.
- On any rejection after the object exists, call `DeleteAsync(key)` before returning.
- Replay: a version with `UploadId == ticket.UploadId` → `Created: false`.
- A unique violation on insert is `DbUpdateException` with an inner `PostgresException` of `SqlState` `23505` and `ConstraintName` `ix_resume_versions_upload_id`. Treat it as a replay after deleting this request's permanent copy.
- Extraction runs with the request token.
- After the commit, `DeleteAsync("incoming/…")` runs in a try/catch that ignores failures.
- If extraction completed, run `AnalyzeLatestAsync(force: false)`.
- `copyLatest` for resumes, in order:
  - new id;
  - `CopyAsync(old key, "resumes/{resumeId}/{newId}{ext}")`;
  - insert the copied row (`UploadId` null);
  - on a `SaveChangesAsync` failure, delete the copy (best effort) and rethrow.
- Analyze and analysis-save on a resume whose latest extraction isn't completed → `DOCUMENT_EXTRACTION_FAILED`. Extracted-text PUT order: version found → latest → extraction completed → text limits.

- [ ] **Step 1: Write the failing tests:**
  - `ResumeUploadTests`. Helper: create an intent, then put the fixture bytes at `storage.Objects[InMemoryDocumentStorage.KeyFromUrl(uploadUrl)]`.
    - `Intent_returns_presigned_url_with_required_content_type_and_writes_no_rows`.
    - `Intent_rejects_wrong_type`, and `Intent_rejects_mismatched_extension` (`cv.docx` with `application/pdf`): both `UPLOAD_INVALID_TYPE` "Upload a PDF or DOCX file.".
    - `Intent_rejects_zero_and_over_5MB`: 0 and 5,242,881 → `UPLOAD_TOO_LARGE` "Files can be at most 5 MB.".
    - `Intent_unknown_resume_is_404`.
    - `Intent_accepts_uppercase_extension` (`CV.PDF`).
    - `Complete_creates_resume_v1_with_analysis_and_moves_object`:
      - 201; `extractionStatus` completed; `analysisStatus` completed;
      - the `incoming/` key is gone and `resumes/<id>/<versionId>.pdf` exists;
      - the body has no `r2ObjectKey` and no URL.
    - `Complete_names_resume_from_base_file_name` (`C:\fakepath\` + 300×`a` + `.pdf` → 200 `a`s).
    - `Complete_with_resumeId_creates_version_2`.
    - `Complete_replay_returns_200_same_resume_and_no_new_version`.
    - `Complete_rejects_invalid_token` and `Complete_rejects_expired_token`. The expired token comes from `host.Services.GetRequiredService<UploadTokens>().Create(ticket, now.AddMinutes(-1))`. Both → `UPLOAD_INVALID` "This upload expired. Choose the file again.".
    - `Complete_rejects_missing_object`.
    - `Complete_rejects_size_mismatch_and_deletes`.
    - `Complete_rejects_hash_mismatch_and_deletes`.
    - `Complete_rejects_object_over_5MB_and_deletes`.
    - `Complete_rejects_signature_mismatch_with_INVALID_TYPE_and_deletes`: DOCX bytes declared as PDF.
    - `Complete_image_only_pdf_returns_201_NO_TEXT_pending_and_no_ai_call`.
    - `Rejections_never_echo_file_name`.
  - `ResumeEndpointTests`:
    - `List_and_get_shapes` (R9, R10).
    - `Get_unknown_is_404_RESUME_NOT_FOUND`.
    - `Rename_validates_1_to_200`.
    - `Extracted_text_edit_in_place_reanalyses`.
    - `Extracted_text_edit_on_used_version_copies_object_and_creates_v2`: the new key exists and v1's key is still present.
    - `Extracted_text_on_failed_extraction_is_409_EXTRACTION_FAILED`.
    - `Extracted_text_on_old_version_is_409_NOT_LATEST`.
    - `Analysis_put_on_failed_extraction_is_409`.
    - `Analyze_on_failed_extraction_is_409`.
    - `Analysis_put_then_force_analyze_overwrites`.
    - `Archive_restore`.
    - `Signed_out_is_401`.
- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Resume"`. Expected: FAIL.
- [ ] **Step 3: Implement** the contracts, tokens, service, endpoints and registration.
- [ ] **Step 4: Run** the Step 2 command, then the whole `dotnet test`. Expected: PASS.
- [ ] **Step 5: Update `docs/API_SPEC.md`:**
  - §6: replace it with R6–R11, R15–R17's resume routes. `complete-upload` takes no `{id}`.
  - §11: add every code from Global Constraints.
- [ ] **Step 6: Commit:** `feat(documents): resume upload, extraction, editing and analysis API (R6–R11, R14–R17, R19, R27)`

---

### Task 8: Web — sidebar, shared analysis components, Job Description pages

**Covers:** R20, R21, R23 (JD and shared states), R26 (list, new-JD flow, analysis states, save, confirm, failed Re-analyse)

**Files:**
- Modify: `web/src/components/app-shell/sidebar.tsx` (`navItems`), `web/src/components/app-shell/app-shell.test.tsx:30`
- Create: `web/src/lib/documents/types.ts`
- Create: `web/src/components/documents/{analysis-panel.tsx, job-description-analysis-form.tsx, list-editors.tsx, inline-name.tsx, status-badge.tsx, new-job-description-form.tsx, job-description-detail.tsx}`
- Create: `web/src/app/(app)/job-descriptions/{page.tsx, new/page.tsx, [id]/page.tsx}`
- Test: `web/src/components/documents/{analysis-panel.test.tsx, new-job-description-form.test.tsx, job-description-detail.test.tsx}`, `web/src/app/(app)/job-descriptions/job-descriptions-page.test.tsx`

**Interfaces:**
- Consumes: Task 6 routes and shapes; `apiFetch`, `ApiError` (`web/src/lib/api/client.ts`, `errors.ts`); `serverApiJson`; the `UnauthorizedError`/`NotReadyError` guards exactly as in `web/src/app/(app)/settings/page.tsx`; `Button`, `Dialog`.
- Produces (Task 9 reuses):
  - `types.ts`: `AnalysisStatus`, `Skill`, `CatalogueSkill`, `JobDescriptionAnalysis`, `ResumeAnalysis`, `JobDescriptionSummary`, `JobDescriptionDetail`, `ResumeSummary`, `ResumeDetail`. These are TS mirrors of the C# records, camelCase.
  - `AnalysisPanel` props:
    - `documentPath: string` (`/api/v1/job-descriptions/<id>` or `/api/v1/resumes/<id>`)
    - `version: { id; analysis; analysisStatus; analysisEdited }`
    - `textAvailable: boolean`
    - `renderForm(analysis, onChange)`
    - `onUpdated(detail: unknown)`
  - `StringListEditor`, `SkillListEditor({ skills, catalogue, onChange })`
  - `InlineName({ value, placeholder, onSave(next: string): Promise<void> })`
  - `StatusBadge({ status })`
- `navItems` order: Dashboard, Job descriptions (`/job-descriptions`, lucide `BriefcaseBusiness`), Resumes (`/resumes`, lucide `FileText`), Settings.

**`AnalysisPanel` states (R23):**
- `completed`: `renderForm` with Save (PUT `…/versions/<id>/analysis`) and Re-analyse.
  - When `analysisEdited`, Re-analyse opens a `Dialog` with "This replaces your edits." and buttons "Re-analyse" and "Cancel".
  - Re-analyse posts `{ force: true }`.
  - An `ApiError` from it keeps the form and shows "Re-analysis failed. Your current analysis is unchanged." above it.
- `failed`: "Analysis failed." with Retry (`{ force: false }`).
- `consent_required`: "Turn on AI features in Settings to analyse this document." with a link to `/settings`, plus Retry.
- `pending` and `textAvailable`: "Analysis didn't finish." with Retry.
- `pending` without text: renders nothing.
- Buttons are disabled while a request runs.

- [ ] **Step 1: Write the failing tests** (pattern: `dashboard.test.tsx` for pages; `developer-profile-form.test.tsx` for client components with mocked `fetch`/`apiFetch`):
  - Update `app-shell.test.tsx:30` to `["Dashboard", "Job descriptions", "Resumes", "Settings"]`.
  - `job-descriptions-page.test.tsx`:
    - `lists_active_with_untitled_fallback_status_badge_and_version`.
    - `archived_toggle_requests_status_archived`: the page gets `searchParams` `{ status: "archived" }` and calls `/api/v1/job-descriptions?status=archived`.
  - `new-job-description-form.test.tsx`:
    - `shows_character_count_and_posts_text_then_navigates`: `router.push("/job-descriptions/<id>")`.
    - `analyse_button_disabled_while_submitting`: the label reads "Analysing…" and a second click sends nothing.
    - `shows_server_validation_message`.
  - `analysis-panel.test.tsx`:
    - One test per state above.
    - `save_puts_analysis_to_version_path`.
    - `reanalyse_confirms_when_edited`: Cancel sends nothing; confirm posts `{ force: true }`.
    - `reanalyse_without_edits_posts_without_confirm`.
    - `failed_reanalyse_keeps_existing_analysis_and_shows_message`.
  - `job-description-detail.test.tsx`:
    - `edits_title_inline`.
    - `saves_text_and_shows_new_version_number`.
    - `archive_then_restore`.
    - `skill_row_offers_catalogue_select`.
- [ ] **Step 2: Run** `rtk vitest run src/components/documents src/app/\(app\)/job-descriptions src/components/app-shell` from `web/`. Expected: FAIL.
- [ ] **Step 3: Implement** the components and pages. Follow `developer-profile-form.tsx` for field classes and error display.
  - The detail page server-fetches the JD and `/api/v1/skills`, and calls `notFound()` on an `ApiError` with status 404.
  - The JD form edits every R13 JD field: seniority is a `<select>` of the five values; list fields are add/remove rows.
- [ ] **Step 4: Run** the Step 2 command, then `rtk vitest run` and `rtk tsc --noEmit` from `web/`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(web): job description pages, analysis panel and sidebar entries (R20, R21, R23, R26)`

---

### Task 9: Web — Resume pages and upload flow

**Covers:** R22, R23 (resume), R26 (upload flow, client-side rejections, resume states)

**Files:**
- Create: `web/src/lib/documents/sha256.ts`
- Create: `web/src/components/documents/{upload-resume.tsx, resume-analysis-form.tsx, resume-detail.tsx}`
- Create: `web/src/app/(app)/resumes/{page.tsx, [id]/page.tsx}`
- Test: `web/src/components/documents/{upload-resume.test.tsx, resume-detail.test.tsx}`, `web/src/app/(app)/resumes/resumes-page.test.tsx`

**Interfaces:**
- Consumes: Task 7 routes and shapes; Task 8 `AnalysisPanel`, `SkillListEditor`, `StringListEditor`, `InlineName`, `StatusBadge`, `types.ts`.
- Produces:
  - `sha256Hex(file: Blob): Promise<string>` uses `crypto.subtle.digest` and returns lowercase hex.
  - `UploadResume({ label: string; resumeId?: string })` navigates to `/resumes/<id>` on success.

**Upload flow (R22):**
1. Client checks, in order:
   - the extension is `.pdf`/`.docx` (case-insensitive) and the type matches, else "Upload a PDF or DOCX file.";
   - the size is 1–5,242,880, else "Files can be at most 5 MB.".
2. Show "Uploading…".
3. `sha256Hex`.
4. `apiFetch` POST `/api/v1/resumes/upload-intents`.
5. Plain `fetch(uploadUrl, { method: "PUT", headers: requiredHeaders, body: file })`. It is not `apiFetch`, so no CSRF header goes to R2. A non-OK response or a throw shows "Upload failed. Try again.".
6. Show "Analysing…" and call `apiFetch` POST `/api/v1/resumes/complete-upload`.
7. `router.push`.

The input has `accept=".pdf,.docx"` and is disabled while busy.

- [ ] **Step 1: Write the failing tests:**
  - `upload-resume.test.tsx`:
    - `uploads_with_intent_put_complete_sequence_and_navigates`: assert the three fetch calls in order, the PUT URL, the `Content-Type` header and the body is the file. Stub `crypto.subtle.digest`.
    - `rejects_wrong_type_client_side_without_requests`.
    - `rejects_over_5MB_client_side_without_requests`.
    - `failed_put_shows_upload_failed`.
    - `upload_input_disabled_while_busy`.
    - `passes_resumeId_for_new_version`.
  - `resume-detail.test.tsx`:
    - `failed_extraction_shows_R8_message_and_upload_new_file`: one test per code with its exact message.
    - `failed_extraction_shows_no_analysis_panel`.
    - `completed_extraction_text_is_editable_and_saves`.
    - `offers_upload_new_version`.
    - `resume_form_edits_years_and_roles`: empty years → null; at most 5 highlights.
  - `resumes-page.test.tsx`: `lists_active_with_archived_toggle_and_upload_action`.
- [ ] **Step 2: Run** `rtk vitest run src/components/documents src/app/\(app\)/resumes` from `web/`. Expected: FAIL.
- [ ] **Step 3: Implement** the components and pages. The resume detail passes `textAvailable = extractionStatus === "completed"` to `AnalysisPanel`.
- [ ] **Step 4: Run** `rtk vitest run` and `rtk tsc --noEmit` from `web/`, then the whole `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(web): resume pages with direct-to-R2 upload (R22, R23, R26)`
