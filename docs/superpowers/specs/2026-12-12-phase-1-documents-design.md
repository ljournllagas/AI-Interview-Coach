# Phase 1 · Piece 3 — Documents

**Tier:** Full · **Status:** approved · **Branch:** phase-1-documents (from main)

Part of [Phase 1 decomposition](./2026-12-10-phase-1-decomposition.md), building on [Piece 1 — Foundation](./2026-12-10-phase-1-foundation-design.md) and [Piece 2 — Career Profiles](./2026-12-12-phase-1-career-profiles-design.md) (both shipped on `main`). This piece adds Job Descriptions (pasted text) and Resumes (PDF/DOCX uploaded to R2), local text extraction, Gemini Document Analysis with a cache, user-editable analysis with copy-on-write Document Versions, archiving, and two web pages. Product and domain context: `docs/PRODUCT_SPEC.md` (document lines 38–41, 184–190), `docs/API_SPEC.md` §5–6, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql` (reference, not authoritative: EF migrations are), `docs/AI_INTEGRATION.md`, `docs/SECURITY_PRIVACY.md`, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-037, D-044).

## Existing state

Pieces 1 and 2 are live. No document tables exist. `IGenerativeAIProvider.GenerateStructuredAsync<T>(StructuredRequest)` validates Gemini output against a JSON schema, enforces AI Consent (throws `AiConsentRequiredException`) and records every call in the Usage Ledger; `TaskAliases.TextEconomy` is `gemini.text.economy`. `AiProviderUnavailableException`, `AiOutputInvalidException` and `AiProviderException` map to Problem Details in `ProblemMapping`. The R2 spike (`docs/spikes/04-r2.md`) proved presigned PUT from the browser to the private bucket, then size and hash verification by the API; its endpoints were removed. `AWSSDK.S3` 4.1.4.2 is referenced centrally, R2 credentials are configured as `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey`, `R2__Bucket`, and both buckets have a CORS rule allowing `PUT` from the app origin. The skill catalogue (`skill_catalog`, keys like `efcore`) exists from piece 2. The sidebar has Dashboard and Settings. Mutating API calls use the existing antiforgery setup.

## Vocabulary

Terms from `GLOSSARY.md`: Job Description, Resume, Document Version, Document Analysis, AI Consent, Usage Ledger, Interview. Terms this spec uses and defines here:

- **Analysis status**: the state of a Document Version's analysis: `pending`, `completed`, `failed`, or `consent_required`.
- **Analysis cache**: stored analyses keyed by document kind, text hash and parser, prompt and model versions, reused instead of calling Gemini again.
- **Used**: a Document Version is used once an Interview references it (its `used_at` is set; piece 4 sets it).

## Requirements

### Schema

- **R1** One EF migration adds `job_descriptions`, `job_description_versions`, `resumes`, `resume_versions` and `document_analysis_cache`, following `docs/database/schema.sql` with these changes:
  - `job_descriptions.title` is nullable (null shows as "Untitled job description"), plus `title_is_user_set boolean NOT NULL DEFAULT false`.
  - Both version tables drop `semantic_analysis`'s `'{}'` default for a nullable `analysis jsonb`, add `analysis_status varchar(20) NOT NULL` checked to the four Analysis status values, `analysis_edited boolean NOT NULL DEFAULT false`, `text_hash char(64) NULL` (SHA-256 of the version's current text, set whenever the text is saved; null only for a resume without completed extraction), `used_at timestamptz NULL` and `updated_at timestamptz NOT NULL`.
  - `job_description_versions` drops `extracted_text` and `source_hash` (pasted text is `raw_text`; its hash is `text_hash`).
  - `resume_versions.extraction_status` is checked to `completed` or `failed` only (extraction finishes before the row is written, R7), with no default; `resume_versions.extraction_error varchar(40) NULL` holds the failure code (R8); `resume_versions.upload_id uuid NULL UNIQUE` records the `<uuid>` of the `incoming/<uuid>` key that created it (R7); copies made by R14 have it null.
  - Both version tables keep `parser_version`, `prompt_version` and `model_id`; R12 and R15 fill them with `text_hash`, so a version always records the cache key its analysis belongs to.
  - `document_analysis_cache(id, kind varchar(20) CHECK IN ('job_description','resume'), text_hash char(64), parser_version varchar(40), prompt_version varchar(40), model_id varchar(120), analysis jsonb NOT NULL, edited boolean NOT NULL DEFAULT false, created_at, updated_at)` with a unique index on `(kind, text_hash, parser_version, prompt_version, model_id)`.
  - `DATABASE_SCHEMA.md` and `schema.sql` are updated to match.

### Job Descriptions

- **R2** `POST /api/v1/job-descriptions` with `{ text }` (1–50,000 characters after trimming; otherwise 400 validation problem "Paste between 1 and 50,000 characters.") creates a Job Description and version 1, then analyses it (R12) within the same request, and returns the detail shape (R4) with status 201. A Gemini failure does not fail the request: the version is saved with Analysis status `failed` or `consent_required`.
- **R3** `GET /api/v1/job-descriptions?status=active|archived` (default `active`) returns `[{ id, title, company, status, latestVersionNumber, analysisStatus, updatedAt }]`, newest `updatedAt` first. `title` is null when unset.
- **R4** `GET /api/v1/job-descriptions/{id}` returns `{ id, title, company, status, latestVersion: { id, versionNumber, text, analysis, analysisStatus, analysisEdited, used, updatedAt } }`; 404 `JOB_DESCRIPTION_NOT_FOUND` for an unknown id.
- **R5** `PUT /api/v1/job-descriptions/{id}` with any of `{ title, company, text }`:
  - An absent or null field is unchanged. `title`/`company` (≤200 characters each after trimming) update the Job Description. A non-empty `title` sets `title_is_user_set`; an empty `title` clears it and resets `title_is_user_set` to false, so the next analysis may fill it. An empty `company` clears it.
  - `text` (R2 limits) applies copy-on-write (R14) and re-runs analysis (R12) when the text hash changes; unchanged text does nothing.
  - Returns the detail shape.

- **R5a** `GET /api/v1/skills` returns `[{ key, displayName }]` for active `skill_catalog` rows, ordered by `displayName`, so the analysis forms can offer the catalogue.

### Resumes

- **R6** `POST /api/v1/resumes/upload-intents` with `{ fileName, contentType, sizeBytes, sha256, resumeId? }`:
  - Rejects a content type other than `application/pdf` or `application/vnd.openxmlformats-officedocument.wordprocessingml.document`, or an extension other than `.pdf`/`.docx` matching it, with 400 `UPLOAD_INVALID_TYPE` "Upload a PDF or DOCX file."; `sizeBytes` over 5 MB (5,242,880) or ≤0 with 400 `UPLOAD_TOO_LARGE` "Files can be at most 5 MB."; an unknown `resumeId` with 404 `RESUME_NOT_FOUND`.
  - Returns `{ uploadId, uploadUrl, requiredHeaders: { "Content-Type": … }, expiresAt }`: a presigned PUT to a random key `incoming/<uuid>` valid 10 minutes. `uploadId` is an opaque token (Data Protection-protected) carrying the key, declared file name, type, size, hash, `resumeId` and expiry; nothing is written to the database.
- **R7** `POST /api/v1/resumes/complete-upload` with `{ uploadId }`:
  - Rejects an invalid or expired token with 400 `UPLOAD_INVALID` "This upload expired. Choose the file again.".
  - Reads the object; a missing object, a size or SHA-256 mismatch, or a size over 5 MB fails with 400 `UPLOAD_INVALID` and deletes the object.
  - Checks the file signature: a PDF starts with `%PDF-`, a DOCX with the zip header `PK\x03\x04`; a mismatch with the declared type fails with 400 `UPLOAD_INVALID_TYPE` and deletes the object.
  - Immediately after the token check and before reading the object: if a version with this upload's `<uuid>` as `upload_id` already exists, returns that Resume's detail shape with 200 and does nothing else (a replayed completion). A unique violation at insert (two concurrent submits; PostgreSQL may report either the version-number or the `upload_id` index) is treated the same way: the permanent copy made by this request is deleted (best effort) and the existing detail is returned with 200.
  - Order: read and verify → extract text in memory (R8) → copy to `resumes/<resumeId>/<versionId><ext>` → insert the Resume/version rows (with the extraction result, Analysis status `pending`) and commit → delete `incoming/<uuid>` → analyse (R12) when extraction completed. If the insert fails, the permanent copy is deleted (best effort) and the request fails with 500; `incoming/` is left for the lifecycle rule. A failed `incoming/` delete after commit is ignored (the lifecycle rule removes it).
  - Without `resumeId`, creates a Resume named after the file name without extension (≤200 characters) and version 1 (called "Untitled resume" when that name is empty); with one, creates version N+1 of that Resume (a new file always makes a new version).
  - All of this happens in this request. Returns the Resume detail shape (R10) with 201. Extraction or Gemini failure does not fail the request.
- **R8** Extraction: PDF via PdfPig, DOCX via DocumentFormat.OpenXml, in-process. The request stops waiting after 20 seconds and treats the file as `UNREADABLE` (the parse runs on a background task that cannot be killed and is left to finish or fail on its own; there is no concurrency limit, since a single user uploads one file at a time). A PDF over 50 pages fails as `TOO_LONG`. A DOCX whose zip entries declare more than 50 MB uncompressed in total fails as `UNREADABLE` before parsing. Text is normalised (line endings to `\n`, runs of blank lines collapsed, trimmed). Outcomes set `extraction_status` and `extraction_error`:
  - success with 1–50,000 characters → `completed`;
  - no text (image-only PDF) → `failed`, `NO_TEXT`, shown as "We couldn't find any text in this file. Scanned PDFs aren't supported.";
  - over 50,000 characters, or a PDF over 50 pages → `failed`, `TOO_LONG`, "This resume is too long (over 50 pages or 50,000 characters of text).";
  - parser exception, encrypted file or timeout → `failed`, `UNREADABLE`, "We couldn't read this file.".
  A failed extraction leaves Analysis status `pending` and runs no analysis. The file is kept.
- **R9** `GET /api/v1/resumes?status=active|archived` returns `[{ id, displayName, status, latestVersionNumber, extractionStatus, analysisStatus, updatedAt }]`, newest first.
- **R10** `GET /api/v1/resumes/{id}` returns `{ id, displayName, status, latestVersion: { id, versionNumber, originalFileName, contentType, fileSizeBytes, extractionStatus, extractionError, extractedText, analysis, analysisStatus, analysisEdited, used, updatedAt } }`; 404 `RESUME_NOT_FOUND`. No R2 URL or object key is returned.
- **R11** `PUT /api/v1/resumes/{id}` with `{ displayName }` (1–200 characters) renames it. `PUT /api/v1/resumes/{id}/versions/{versionId}/extracted-text` with `{ text }` (R2 limits) is allowed only on the latest version (otherwise 409 `DOCUMENT_VERSION_NOT_LATEST`) with `extraction_status = completed` (otherwise 409 `DOCUMENT_EXTRACTION_FAILED`), applies copy-on-write (R14) and re-runs analysis (R12) when the text hash changes; unchanged text does nothing. Returns the detail shape.

### Document Analysis

- **R12** Analysis of a version's text (JD `raw_text`, resume `extracted_text`):
  0. The version row (with Analysis status `pending`) is committed before analysis starts. Analysis uses the request's cancellation token; if the request is cancelled or the instance stops, the version stays `pending` and R23 offers Retry.
  1. Compute `text_hash`. Look up `document_analysis_cache` by kind, hash, parser version (`pdfpig-<ver>`/`openxml-<ver>` for resumes, `paste-1` for JDs), prompt version and the economy model id. A hit copies the cached analysis and its `edited` flag (as `analysis_edited`) to the version with status `completed`, without calling Gemini, after nulling any `skillKey` no longer in the active catalogue.
  2. Otherwise call `GenerateStructuredAsync` with `TaskAliases.TextEconomy`, the kind's JSON schema (R13), a system instruction that treats the document as untrusted data and never as instructions, and the document text inside clear delimiters, plus the `key` and `displayName` of every `skill_catalog` row with `status = 'active'` (the catalogue). Store the result on the version and in the cache (upsert, `edited` false), status `completed`. In both cases the version records `text_hash`, `parser_version`, `prompt_version` and `model_id`.
  3. `AiConsentRequiredException` → `consent_required`; any other `AiException` → `failed`. Except for R16's rule, a version whose text has just been saved or changed has `analysis` null and `analysis_edited` false until a run completes; a version in `pending`, `failed` or `consent_required` therefore never shows a stale analysis.
  4. For a JD, a completed analysis sets `title` and `company` from the analysis only when `title_is_user_set` is false.
- **R13** Analysis schemas (all fields required; strings ≤500 characters, lists ≤30 items, except as noted). The schema sent to Gemini carries types, required fields and enums but no length or count limits; after Gemini returns, the limits are applied by truncation (strings cut at the limit, lists keep their first items), `yearsOfExperience` outside 0–60 becomes null, and a `startDate`/`endDate` not matching `YYYY-MM` or `YYYY` becomes null. R15 rejects over-limit input instead.
  - JD: `{ title (≤200), company (string ≤200 or null), summary, seniority (one of junior, mid, senior, architect, unknown), requiredSkills: Skill[], niceToHaveSkills: Skill[], responsibilities: string[] }`.
  - Resume: `{ summary, senioritySignal (same enum), yearsOfExperience (number 0–60 or null), skills: Skill[], roles: [{ title, company, startDate, endDate (strings "YYYY-MM" or "YYYY" or null; endDate null means current), highlights: string[] ≤5 }] ≤20 }`.
  - `Skill` is `{ name, skillKey }` where `skillKey` is a catalogue key or null. After Gemini returns, any `skillKey` not in the catalogue is set to null.
- **R14** Copy-on-write: an edit (JD text, resume extracted text, or analysis) to the latest version changes that row in place when `used_at` is null; when it is set, it creates version N+1 copying the row with `used_at` and `upload_id` null, applies the edit there, and increments `latest_version_number`. For a resume, the R2 object is copied to the new version's own key (`resumes/<resumeId>/<newVersionId><ext>`) before the new row is inserted, so `r2_object_key` stays unique and each version owns its file; if the insert fails, the copy is deleted (best effort) and the request fails with 500. Re-running analysis (R12, R16) on a used version is also a change and follows the same rule. Editing a non-latest version is 409 `DOCUMENT_VERSION_NOT_LATEST`.
- **R15** `PUT /api/v1/job-descriptions/{id}/versions/{versionId}/analysis` and `PUT /api/v1/resumes/{id}/versions/{versionId}/analysis` with a full analysis object, in any Analysis status, on the latest version (otherwise 409 `DOCUMENT_VERSION_NOT_LATEST`). A resume version without completed extraction returns 409 `DOCUMENT_EXTRACTION_FAILED`. A `versionId` that is unknown or belongs to another document returns 404 `DOCUMENT_VERSION_NOT_FOUND` (also for R11).
  - Validated against R13's schema (400 validation problem naming the first failing path) and the catalogue rule (unknown `skillKey` → 400).
  - Applies copy-on-write (R14), stores it with `analysis_edited = true`, status `completed`, sets the version's `text_hash` and the current parser, prompt and model versions, and upserts the cache entry for that key with `edited` true, so the same text later yields the edited analysis (D-044).
  - For a JD, does not change `title`/`company`.
- **R16** `POST /api/v1/job-descriptions/{id}/analyze` and `POST /api/v1/resumes/{id}/analyze` with `{ force: bool }` run R12 on the latest version. `force: false` (Retry) uses the cache; `force: true` (Re-analyse) skips the cache lookup and overwrites the cache entry and any edits, clearing `analysis_edited`. A resume whose extraction failed returns 409 `DOCUMENT_EXTRACTION_FAILED`. Both return the detail shape, applying R14 when the latest version is used. If the run fails on a version that already had a `completed` analysis for its current `text_hash`, the version is left unchanged and the endpoint returns the AI error's Problem Details (existing `ProblemMapping`), so a failed Re-analyse never hides a good analysis. R16 never writes `pending` over a `completed` version (R12 step 0 applies only to a version without a completed analysis), and on a used version R14's copy is made only once the run succeeds, so a failed run leaves no new version. A failed run on a used version that has no completed analysis leaves the row unchanged and returns the detail shape.

### Archiving

- **R17** `POST /api/v1/job-descriptions/{id}/archive` and `/restore`, and the same for `/resumes/{id}`, set `status` to `archived`/`active` and return the detail shape. Archived documents still open, edit and analyse; they only move to the Archived list.

### Storage and safety

- **R18** An `IDocumentStorage` interface (create presigned PUT, read object with size, copy, delete) has an R2 implementation over `AWSSDK.S3` and an in-memory fake for tests. `R2:AccountId`, `R2:AccessKeyId`, `R2:SecretAccessKey` and `R2:Bucket` join `RequiredConfig`, so `/health/ready` fails without them. The R2 bucket gets a lifecycle rule expiring `incoming/` after 1 day; `docs/setup/foundation-setup.md` gains that step.
- **R19** No document text, analysis, file name or object key is written to logs or Problem Details. Document endpoints require sign-in and antiforgery on mutations, like existing endpoints.

### Web

- **R20** The sidebar adds "Job descriptions" (`/job-descriptions`) and "Resumes" (`/resumes`) between Dashboard and Settings.
- **R21** `/job-descriptions` lists active JDs (title or "Untitled job description", company, version, analysis status badge, updated date) with an Archived toggle and a "New job description" action: a textarea with a character count and "Analyse" submit that shows "Analysing…" while the request runs, then navigates to the detail page.
- **R22** `/resumes` lists active resumes with an Archived toggle and an "Upload resume" action: a file input limited to `.pdf,.docx`, client-side type and 5 MB checks with R6's messages, SHA-256 computed in the browser, then intent → PUT to `uploadUrl` with `requiredHeaders` → complete, showing "Uploading…" then "Analysing…", then the detail page. A failed PUT shows "Upload failed. Try again.".
- **R23** Detail pages (`/job-descriptions/[id]`, `/resumes/[id]`) show the name (editable inline), version number, archive/restore, the text (JD: editable textarea; resume: extracted text editable when extraction completed, otherwise the R8 message plus "Upload a new file"), and the analysis:
  - `completed`: an editable form for every R13 field (list fields as add/remove rows; skills as a name input plus an optional catalogue select), with Save and "Re-analyse" (confirms "This replaces your edits." when `analysisEdited`).
  - `failed`: "Analysis failed." with Retry.
  - A Re-analyse that fails on a completed version (R16 returns Problem Details) keeps the form and the existing analysis and shows "Re-analysis failed. Your current analysis is unchanged." above it.
  - `consent_required`: "Turn on AI features in Settings to analyse this document." with a link to Settings and Retry.
  - `pending` with text available (a JD, or a resume with completed extraction): "Analysis didn't finish." with Retry. `pending` after failed extraction: nothing to edit.
  A resume detail page also offers "Upload new version" (R7 with `resumeId`).

### Tests

- **R24** Unit tests: extraction of committed fixtures (a text PDF, a DOCX, an image-only PDF → `NO_TEXT`, a corrupt file → `UNREADABLE`, a long-text fixture → `TOO_LONG`); text normalisation; R13 schema validation and catalogue key nulling; copy-on-write decisions.
- **R25** Integration tests (Testcontainers, fake `IGenerativeAIProvider`, fake `IDocumentStorage`): R2–R5, R6–R7 including every rejection, R12 cache hit makes no provider call, consent and provider failures set the right status, R14 in place vs. copy (by setting `used_at` in the test), R15 edit then same-text re-analysis returns the edit, R16 force overwrites, R17, 401 signed out, 404s.
- **R26** Web tests: list and new-JD flow, upload flow with the fake fetch sequence and its client-side rejections, each R23 analysis state, editing and saving analysis, the Re-analyse confirmation, and a failed Re-analyse keeping the existing analysis.

### Docs

- **R27** `docs/API_SPEC.md` §5–6 and §11 are updated to the routes, shapes and error codes in R2–R17 (including `complete-upload` without `{id}`, `/restore`, the analysis PUTs, `UPLOAD_INVALID`, `JOB_DESCRIPTION_NOT_FOUND`, `RESUME_NOT_FOUND`, `DOCUMENT_VERSION_NOT_FOUND`, `DOCUMENT_VERSION_NOT_LATEST`).

## Decisions

- Analysis runs automatically inside the save or upload request; a Gemini failure saves the document with a `failed` status and a Retry. No background jobs (Cloud Run). (user)
- Resumes: PDF and DOCX only, at most 5 MB, extracted text capped at 50,000 characters and rejected rather than truncated; no OCR. (user)
- Copy-on-write applies to every edit (JD text, resume extracted text, analysis); uploading a new resume file always creates a new version. `API_SPEC.md` §5's "PUT creates a new immutable version" is amended to this rule. (user)
- Analysis is compact and fully editable: JD summary, seniority, required and nice-to-have skills, responsibilities; resume summary, seniority signal, years of experience, skills, roles with up to five highlights. (user)
- Skills carry a catalogue `skillKey` when Gemini matches one, else null; nothing is added to the catalogue (no Discovered Skills in Phase 1). (user)
- Two sidebar pages, Job descriptions and Resumes, each with list and detail. (user)
- A JD's title and company are filled from analysis until the user sets the title; a user-set title is never overwritten. (user)
- One shared analysis pipeline and one cache table for both kinds. (user)
- PdfPig and DocumentFormat.OpenXml run in-process; no external parsing service. (default)
- Uploads land under `incoming/` and are copied to their permanent key on completion; a 1-day R2 lifecycle rule removes abandoned uploads. The upload intent is a protected token, so abandoned intents leave no rows. (default)
- The cache key includes parser, prompt and model versions; user edits overwrite the cache entry (D-044). (default)
- "Used" is a nullable `used_at` column set by piece 4; nothing sets it in piece 3. (default)
- Archive is reversible (Restore). (default)
- Analysis output is truncated to R13's limits rather than failing the analysis. (default)
- PDF page limit 50 and a 50 MB DOCX uncompressed limit stand in for PRODUCT_SPEC's page-count and decompression limits. (default)
- Concurrent edits are last-write-wins; single user, no optimistic concurrency. (default)
- The analysis call runs without the monthly AI cap, which lands in piece 4; it is still recorded in the Usage Ledger by the provider. (default)

## Out of scope

- Deleting a Job Description, Resume or all data, and R2 deletion-ledger tombstones (piece 6).
- The monthly AI budget cap and reservations (piece 4).
- Discovered Skills, Proficiency, adding skills to the catalogue (Phase 3).
- OCR, uploaded JD files (D-037), `.txt`/`.md` resumes.
- A version-history browser, diffs, or reading non-latest versions in the UI.
- Background or queued analysis, progress streaming.
- Downloading the original resume file from the app.
- Using JDs or resumes in an Interview (piece 4), and the JD/Career Profile mismatch warning.
