# Prep Briefs Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Generate and persist a Job-Specific Prep Brief from a Job Description version, optional Resume version and current Career Profile Progress evidence, then surface it on the Job Description page with requirement match, priority gaps, likely questions, study actions and a practice link.

**Architecture:** New `prep_briefs` rows hold immutable generated artifacts keyed by exact input versions and the SHA-256 of the fenced prompt user content. `PrepBriefService` validates inputs in a fixed order, reads Progress via existing services, calls the reasoning model with a new `PrepBriefPrompts`/embedded schema, normalizes with `PrepBriefValidation`, persists and projects the view. Three Minimal API endpoints support POST generation, GET by id and GET newest matching by Job Description. The Job Description page loads profile/resume options server-side and renders a client `PrepBriefPanel` after the Analysis card.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql (snake_case), xUnit v3 + Testcontainers, Next.js App Router, TypeScript, React Testing Library + Vitest.

**Spec:** `docs/superpowers/specs/2026-12-16-prep-briefs-design.md`
**Branch:** phase-4-enhancements (from main) — final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(prep-briefs): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- Glossary terms: **Prep Brief**, **Job Description**, **Resume**, **Career Profile**, **Progress**, **Report**, **Interview**. Avoid "application fit", "match report", "study plan" as product terms.
- No AI attribution/tool names in commits, code or comments; no workflow/plan/AC references in code, comments or test names; commit subject imperative ≤72 chars; never push/deploy.
- Schema exactness (R1): table `prep_briefs`; `id uuid PK DEFAULT gen_random_uuid()`, `job_description_version_id uuid NOT NULL REFERENCES job_description_versions(id) ON DELETE CASCADE`, `resume_version_id uuid NULL REFERENCES resume_versions(id) ON DELETE CASCADE`, `career_profile_id uuid NOT NULL REFERENCES career_profiles(id) ON DELETE RESTRICT`, `input_hash char(64) NOT NULL`, `prompt_version varchar(40) NOT NULL`, `model_id varchar(120) NOT NULL`, `content jsonb NOT NULL`, `created_at timestamptz NOT NULL`, `updated_at timestamptz NOT NULL`. Index names: `ix_prep_briefs_job_description_version_id`, `ix_prep_briefs_resume_version_id`, `ix_prep_briefs_career_profile_id`, `ix_prep_briefs_lookup` on `(job_description_version_id, career_profile_id, input_hash)`. No unique constraint.
- Error contracts: 400 validation field `careerProfileKey` "Choose a career profile."; 404 `JOB_DESCRIPTION_NOT_FOUND` "Job description not found."; 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found."; 403 `CONSENT_REQUIRED` "AI consent is required."; 409 `PREP_BRIEF_INPUT_NOT_READY` "Analyse the job description and resume before generating a prep brief."; 404 `DOCUMENT_VERSION_NOT_FOUND` "Document version not found."; 404 `PREP_BRIEF_NOT_FOUND` "Prep brief not found."; 502 `AI_OUTPUT_INVALID` "The AI provider returned output that could not be used."; existing AI mapping for 403/409/502/503 provider errors.
- Validation order for POST: (1) blank/trimmed `careerProfileKey` 400; (2) load Job Description by id 404; (3) active current published Career Profile via `ProgressProfileContext.LoadAsync` 404; (4) AI consent current via `SettingsService.GetStateAsync` 403; (5) Job Description latest version (`LatestVersionNumber`) requires `AnalysisStatus == completed && Analysis is not null` else 409; (6) when `resumeVersionId` given: Resume Version exists 404, then `AnalysisStatus == completed && Analysis is not null` else 409. Nested GET runs 1, 2, 3, 5, 6 (skips 4).
- Prompt constants (R4): `PrepBriefPrompts.PromptVersion = "prep-brief-1"`; `MaxJobDescriptionCharacters = 12000`; `MaxResumeCharacters = 12000`; `MaxAnalysisCharacters = 8000`; `MaxProgressCharacters = 4000`; job title/company fields each bounded 200. Fences `----- BEGIN UNTRUSTED DATA -----` / `----- END UNTRUSTED DATA -----`; replace any occurrence of either marker inside a value with `[data marker removed]`. Truncation keeps exactly `limit` characters as `(limit - 1)` characters plus `.` and never splits a UTF-16 surrogate pair. `OperationId(Guid jobVersionId)` returns `$"prep-brief:{jobVersionId}:gen:{Guid.NewGuid().ToString("N")[..8]}"`.
- Prompt input record (Infrastructure.PrepBriefs):
  `PrepBriefPromptInput(string JobDescriptionTitle, string JobDescriptionCompany, int JobDescriptionVersionNumber, string JobDescriptionText, string JobDescriptionAnalysisJson, string? ResumeName, int? ResumeVersionNumber, string? ResumeText, string? ResumeAnalysisJson, string CareerProfileDisplayName, ProgressOverviewView Overview, SkillsProgressView Skills)`.
  UserContent deterministic format: instructions for job-specific prep brief, then exactly five fenced untrusted blocks (`----- BEGIN UNTRUSTED DATA -----` ... `----- END UNTRUSTED DATA -----`) in this order: (1) job description block containing title/company/version lines and truncated job description text (title/company trimmed, empty string when unset, each bounded to 200 chars), (2) job description analysis JSON, (3) resume block (`Resume: {name} (version {n})` plus truncated resume text when selected, otherwise `No resume version was selected.`), (4) resume analysis JSON or `No resume analysis.` when no resume selected, (5) progress evidence summary (career profile display name, completed report count, dimension averages, recurring gaps, skills with proficiency or "not yet assessed", in service order; total capped to `MaxProgressCharacters`); then explicit JSON schema output requirements including field names and "Do not invent resume or interview evidence."; `PlainLanguageRules.FeedbackRules` included. All user values (title, company, resume name, text, analyses, progress labels) pass through `Safe(Truncate(value, limit))`; the completed UserContent has exactly five BEGIN and five END marker lines. SystemInstruction includes untrusted-data contract, never invent evidence, schema-only response.
- Normalization bounds (`PrepBriefValidation.Normalize(PrepBriefModel? model) -> PrepBriefContent?`): trim all strings; surrogate-safe truncation. `summary` non-empty, ≤1000. `requirements`: keep entries with non-empty `requirement` and `action` and valid `importance`/`status` after trim/lowercase; `importance ∈ required|nice_to_have|responsibility`, `status ∈ strong|partial|gap`; truncate requirement 300, resumeEvidence 500, interviewEvidence 500, action 400; blank evidence becomes "No resume evidence." / "No interview evidence yet."; first 15. `gaps`: valid `priority ∈ high|medium|low`, non-empty `title` and `action`, dedupe title case-insensitively, truncate title 200/why 500/action 400, first 5. `likelyQuestions`: valid `kind ∈ technical|behavioral`, non-empty `question`, truncate question 300/focus 120 (blank focus → "General"), first 10. `studyActions`: trim non-empty, truncate 300, dedupe ordinal, first 8. Return null when summary/requirements/likelyQuestions/studyActions ends empty; gaps may be empty.
- Input hash: `inputHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userContent))).ToLowerInvariant()`. Nested GET matches exact `JobDescriptionVersionId`, `CareerProfileId`, `ResumeVersionId` null equality, `InputHash`, `PromptVersion = PrepBriefPrompts.PromptVersion`, `ModelId = GeminiOptions.ReasoningModelId`; order `CreatedAt` desc then `Id` desc.
- View `careerProfileDisplayName`: current published profile display name via current version; if no current published version, newest `CareerProfileVersion` for that profile ordered `VersionNumber` desc then `PublishedAt` desc `DisplayName`. `jobDescriptionTitle` = trimmed job title or "Untitled job description". Resume fields null when no resume; otherwise from linked Resume and Version.
- API routes: `POST /api/v1/job-descriptions/{id:guid}/prep-briefs` (auth + antiforgery, body `PrepBriefInput`, 201 + Location `/api/v1/prep-briefs/{view.Id}`), `GET /api/v1/prep-briefs/{id:guid}` (auth), `GET /api/v1/job-descriptions/{id:guid}/prep-brief?careerProfileKey=&resumeVersionId=` (auth). Register `PrepBriefService` scoped and `PrepBriefEndpoints.Map(app)` in `Program.cs`.
- UI copy (R6): heading "Prep brief"; empty state "No prep brief yet. Generate one for this job description."; loading status "Loading prep brief…"; buttons "Generate prep brief"/"Regenerate prep brief"/"Generating…"; link "Start an interview for this role"; no-profile message "No active Career Profile is available to generate a prep brief."; disabled precedence copy: consent not current → "AI consent is not current. Review it in Settings before generating a prep brief." with link to `/settings#privacy`; job analysis incomplete → "Analyse the job description first."; `textDirty` → "Save or discard the job description text before generating a prep brief."; selected resume incomplete → "Analyse the selected resume first.". Labels: importance `required`→Required, `nice_to_have`→Nice-to-have, `responsibility`→Responsibility; status `strong`→Strong, `partial`→Partial, `gap`→Gap; priority `high`→High, `medium`→Medium, `low`→Low; kind `technical`→Technical, `behavioral`→Behavioral. Sections: "Requirement match", "Priority gaps", "Likely interview questions", "Study actions"; evidence/action prefixes "Resume evidence:", "Interview evidence:", "Action:", priority label "Priority:", kind label "Kind:", focus label "Focus:".
- Panel props: `jobDescriptionId`, `jobVersionId`, `jobAnalysisUpdatedAt`, `jobAnalysisStatus`, `jobTitle`, `jobCompany`, `textDirty`, `aiConsentState`, `profiles`, `resumes`, `defaultCareerProfileKey`. Job-input key is all five job props (`jobVersionId|jobAnalysisUpdatedAt|jobAnalysisStatus|jobTitle|jobCompany`); any selection or job-input change increments a request token even when no GET runs, clears brief/error, and skips GET when JD analysis not completed or selected resume analysis not completed. Selects disabled during POST; POST response applied only if profile/resume/key still match; otherwise discarded and generating clears/enables button. Error fallbacks: load "Couldn't load the prep brief. Try again."; generate "Couldn't generate the prep brief. Try again.".
- Practice link: `/interviews/new?profile={careerProfileKey}&jd={jobDescriptionId}` plus `&resume={resumeId}` when non-null; build with `URLSearchParams`/encoded values.
- Test commands: `dotnet test`; from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Integration tests require Docker.

## Review Focus

1. **Prompt fence cannot be closed or inflated by document content.** Task 2 `User_content_fences_untrusted_sections_and_removes_markers` and `User_content_truncates_each_section_to_its_cap`.
2. **Bad model output never stores unsafe/empty briefs or splits surrogates.** Task 2 `Normalize_trims_lowercases_bounds_and_defaults_evidence`, `Normalize_drops_invalid_entries_and_returns_null_when_required_sections_empty` and `Normalize_does_not_split_surrogate_pairs`; Task 3 `Ai_failure_and_invalid_output_write_no_row_and_retry_works`.
3. **Validation order, consent, and no AI calls on errors.** Task 3 `Validation_and_error_order_and_no_ai_on_errors`.
4. **Input-hash exact matching and title/analysis invalidation.** Task 3 `Generate_matches_nested_get_and_invalidates_on_input_changes`.
5. **Panel lifecycle: stale loads, refetch on job-input changes, discarded POST clears busy.** Task 4 `selection_and_job_input_changes_increment_token_and_clear_stale_brief`, `generate_discards_response_when_inputs_change_and_re_enables`.

---

### Task 1: Prep Brief persistence, domain, contracts and migration

**Covers:** R1, R3 (contract shapes), R5 (cascade schema)

**Files:**
- Create: `src/InterviewCoach.Domain/PrepBriefs/PrepBrief.cs`
- Create: `src/InterviewCoach.Application/PrepBriefs/PrepBriefContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/PrepBriefConfiguration.cs`
- Create: migration `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_PrepBriefs.cs` (generated)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs` (`DbSet<PrepBrief> PrepBriefs`)
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (insert `"prep_briefs"` between `"practice_drills"` and `"profile_competencies"`)
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs`, `tests/InterviewCoach.IntegrationTests/Deletion/DeletionTestBase.cs` (add `DELETE FROM prep_briefs;` before other deletes)
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/PrepBriefPersistenceTests.cs`

**Interfaces:**
- Domain `InterviewCoach.Domain.PrepBriefs.PrepBrief`: `Guid Id; Guid JobDescriptionVersionId; Guid? ResumeVersionId; Guid CareerProfileId; string InputHash = ""; string PromptVersion = ""; string ModelId = ""; string Content = "{}"; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt;`.
- Application `InterviewCoach.Application.PrepBriefs`:
  - `PrepBriefContent(string Summary, IReadOnlyList<PrepRequirementView> Requirements, IReadOnlyList<PrepGapView> Gaps, IReadOnlyList<PrepQuestionView> LikelyQuestions, IReadOnlyList<string> StudyActions)`
  - `PrepRequirementView(string Requirement, string Importance, string Status, string ResumeEvidence, string InterviewEvidence, string Action)`
  - `PrepGapView(string Title, string Priority, string Why, string Action)`
  - `PrepQuestionView(string Question, string Kind, string Focus)`
  - `PrepBriefView(Guid Id, Guid JobDescriptionId, Guid JobDescriptionVersionId, string JobDescriptionTitle, int JobDescriptionVersionNumber, Guid? ResumeId, Guid? ResumeVersionId, string? ResumeName, int? ResumeVersionNumber, string CareerProfileKey, string CareerProfileDisplayName, PrepBriefContent Content, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)`
  - `PrepBriefInput(string? CareerProfileKey, Guid? ResumeVersionId)`
  - Model records for AI: `PrepBriefModel(string? Summary, IReadOnlyList<PrepRequirementModel>? Requirements, IReadOnlyList<PrepGapModel>? Gaps, IReadOnlyList<PrepQuestionModel>? LikelyQuestions, IReadOnlyList<string>? StudyActions)`, `PrepRequirementModel(string? Requirement, string? Importance, string? Status, string? ResumeEvidence, string? InterviewEvidence, string? Action)`, `PrepGapModel(string? Title, string? Priority, string? Why, string? Action)`, `PrepQuestionModel(string? Question, string? Kind, string? Focus)`.
  - `PrepBriefErrors.NotFound = (404, "PREP_BRIEF_NOT_FOUND", "Prep brief not found.")`; `PrepBriefErrors.InputNotReady = (409, "PREP_BRIEF_INPUT_NOT_READY", "Analyse the job description and resume before generating a prep brief.")`.
- EF configuration matches Global Constraints table/FKs/index names; `Content` `jsonb`, `InputHash` `char(64)` / fixed length, `PromptVersion` 40, `ModelId` 120; `OnDelete(DeleteBehavior.Cascade)` for versions; `Restrict` for profile.

- [ ] **Step 1: Write failing persistence tests** in `PrepBriefPersistenceTests(ApiFactory factory) : IAsyncLifetime` with `[Collection("api")]`; cleanup runs in this exact order (Interviews restrict-reference Profile versions/JDs/Resumes, so delete Interviews before document rows): `DELETE FROM prep_briefs; DELETE FROM practice_drills; DELETE FROM skill_assessments; DELETE FROM learning_recommendation_sources; DELETE FROM learning_recommendations; DELETE FROM interview_turns; DELETE FROM interviews; DELETE FROM job_description_versions; DELETE FROM job_descriptions; DELETE FROM resume_versions; DELETE FROM resumes; DELETE FROM document_analysis_cache; DELETE FROM deletion_tombstones; DELETE FROM ai_usage_ledger;` then reset `app_settings` consent (`ai_consent_at = now(), ai_consent_version = '2026-12-10', ai_consent_withdrawn_at = NULL`) and `developer_profile` fields as in `DeletionTestBase`. Do not insert or delete `career_profiles`/`career_profile_versions` rows: reuse the already-published profile via `db.CareerProfiles.OrderBy(row => row.ProfileKey).FirstAsync(Ct)` and its current published version (`db.CareerProfileVersions.FirstAsync(row => row.CareerProfileId == profile.Id, Ct)`); seed only JobDescription+Version and Resume+Version helpers. Tests:
  - `Schema_round_trips_nullable_resume_and_cascades_from_job_and_resume`: insert a brief with `ResumeVersionId = null` and one with a resume id; assert read fields; call `db.JobDescriptions.Remove(job); await db.SaveChangesAsync(Ct)` → briefs for that job 0; insert another resume brief and call `db.ResumeVersions.Remove(resumeVersion); await db.SaveChangesAsync(Ct)` → 0; insert another brief and execute raw `DELETE FROM career_profiles WHERE id = {profileId}` → `PostgresException.SqlState == "23503"` (FK restrict) and brief still present.
  - `Schema_accepts_fixed_timestamps_and_json_content`: seed with fixed `new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero)`, read back `CreatedAt`/`UpdatedAt` equal and `Content == """{"summary":"fit"}"""` or exact JSON string used.
- [ ] **Step 2: Run failing tests:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefPersistenceTests"`. Expected: FAIL/compile missing entity.
- [ ] **Step 3: Implement entity/contracts/configuration/DbSet; generate migration with build:** `dotnet ef migrations add PrepBriefs -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`. Inspect migration has only `prep_briefs` table/columns/FKs/checks (none) and four named indexes; no unrelated changes. Update `InitialMigrationTests` and test cleanup SQL.
- [ ] **Step 4: Run persistence + migration tests:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefPersistenceTests|FullyQualifiedName~InitialMigrationTests"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(prep-briefs): schema, domain and migration (R1)"`.

---

### Task 2: Prep Brief prompt, embedded schema and normalization

**Covers:** R4

**Files:**
- Create: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBrief.schema.json`
- Create: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs`
- Create: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefValidation.cs`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj` (`<EmbeddedResource Include="PrepBriefs\*.schema.json" />`)
- Test: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefPromptsTests.cs`
- Test: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefValidationTests.cs`

**Interfaces:**
- `PrepBriefPromptInput` record in namespace `InterviewCoach.Infrastructure.PrepBriefs` matching Global Constraints exact parameter list/order.
- `public static class PrepBriefPrompts`: constants in Global Constraints; `public const string SystemInstruction`; `public static string SchemaJson { get; }` loading embedded resource `InterviewCoach.Infrastructure.PrepBriefs.PrepBrief.schema.json`; `public static string OperationId(Guid jobVersionId)`; `public static string UserContent(PrepBriefPromptInput input)`.
- `public static class PrepBriefValidation`: `public static PrepBriefContent? Normalize(PrepBriefModel? model)` implementing exact Global Constraints bounds/enums/defaults/dedupe/null rules with a surrogate-safe `Truncate` helper.
- Schema JSON required fields `summary, requirements, gaps, likelyQuestions, studyActions`; nested required fields per record; property enums exact allowed strings; `additionalProperties: false` and no unsupported maxLength/maxItems keywords (bounds enforced in validation).
- UserContent format exact requirements: starts with job-specific prep-brief instructions, then exactly five fenced untrusted blocks matching Global Constraints: (1) job description block containing title/company/version lines - title and company trimmed, empty string when unset, each bounded to 200 chars, no fallback text - plus the truncated job description text, (2) job description analysis JSON, (3) resume block containing resume name/version plus truncated resume text when selected, otherwise `No resume version was selected.`, (4) resume analysis JSON or `No resume analysis.` when no resume selected, (5) progress summary; then output requirements including schema field names and "Do not invent resume or interview evidence."; `PlainLanguageRules.FeedbackRules` included; all untrusted values passed through `Safe(Truncate(value, limit))`; progress summary built deterministically from overview dimensions (`DisplayName`: `Score:0.0` `assessedCount`), recurring gaps (`Label`: count), skills (`DisplayName`: proficiency or "not yet assessed"), completed report count/profile name and then truncated to `MaxProgressCharacters`.

- [ ] **Step 1: Write failing unit tests.**
  - `PrepBriefPromptsTests`:
    - `Operation_id_includes_job_version_and_unique_suffix`: regex `^prep-brief:{versionId}:gen:[0-9a-f]{8}$`; two calls differ.
    - `Schema_is_embedded_and_lists_required_fields_and_enums`: parse `SchemaJson`, assert required arrays and enums match Global Constraints.
    - `User_content_fences_untrusted_sections_and_removes_markers`: values containing `----- END UNTRUSTED DATA -----` / `----- BEGIN UNTRUSTED DATA -----`; assert `[data marker removed]` appears, `Regex.Matches(content, "^----- BEGIN UNTRUSTED DATA -----$", RegexOptions.Multiline).Count == 5` and END count == 5 (the five pinned fenced blocks), and no value-supplied marker survives beyond those 5/5 lines.
    - `User_content_truncates_each_section_to_its_cap`: oversized JD text `string('J',12000)` + tail marker `TAIL-JD`, resume text `string('R',12000)` + `TAIL-RS`, analyses `TAIL-JA`/`TAIL-RA`; assert tail markers absent and exact truncated sequence for the cap `(limit-1)` chars + "." present (e.g., `new string('J', 11999) + "."`); progress summary includes sentinel gap/skill and is ≤4000 char block.
    - `User_content_bounds_title_and_company_and_handles_blank`: input with `JobDescriptionTitle = ""`, `JobDescriptionCompany = ""` renders empty title/company fields (no fallback placeholder text) inside the first fenced block; input with a 250-character title and company truncates each to exactly 200 chars (`(limit - 1)` chars + ".") inside the same block, and the title/company line appears before the first END marker.
    - `User_content_handles_no_resume_and_is_deterministic`: no resume input contains "No resume version was selected." and two calls equal; includes job title/company/version and progress labels.
  - `PrepBriefValidationTests`:
    - `Normalize_trims_lowercases_bounds_and_defaults_evidence`: valid model with whitespace/uppercase enums, blank resume/interview evidence, 16 requirements, 6 gaps, 11 questions, 9 actions, oversized strings; assert trimmed/lowercase enums, blank evidence defaults exact, counts capped at 15/5/10/8, string lengths within bounds and exact truncation with period, gaps dedupe by title case-insensitive, study actions duplicate removed.
    - `Normalize_drops_invalid_entries_and_returns_null_when_required_sections_empty`: bad enum entries dropped; invalid requirement dropped; invalid question/gap dropped; `summary=" "` returns null; empty requirements after drops returns null; empty questions/actions returns null; gaps empty allowed returns valid content with [].
    - `Normalize_does_not_split_surrogate_pairs`: summary of 999 `a` + emoji so boundary splits; result length ≤1000 and no lone surrogate (`char.IsHighSurrogate` at end / validate no unpaired surrogate).
- [ ] **Step 2: Run failing tests** from root: `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBrief"`. Expected: FAIL/compile missing classes.
- [ ] **Step 3: Implement schema, prompts, validation, csproj embedded include.**
- [ ] **Step 4: Run tests:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBrief"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(prep-briefs): prompt, schema and validation (R4)"`.

---

### Task 3: Prep Brief service, endpoints and integration tests

**Covers:** R2, R3, R5, R4 (AI call integration)

**Files:**
- Create: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/PrepBriefEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (`AddScoped<PrepBriefService>()`, `PrepBriefEndpoints.Map(app)`)
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/FakeAiProvider.cs` (add `public string ModelId { get; set; } = "test-economy";` and return it from `GenerateStructuredAsync` instead of the literal `"test-economy"`; existing tests keep the same default)
- Test: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs`

**Interfaces:**
- Service `PrepBriefService(AppDbContext db, IGenerativeAIProvider ai, SettingsService settings, ProgressService progress, GeminiOptions gemini, TimeProvider clock)` in namespace `InterviewCoach.Infrastructure.PrepBriefs`:
  - `public async Task<DocumentOutcome<PrepBriefView>> GenerateAsync(Guid jobDescriptionId, PrepBriefInput input, CancellationToken ct)`
  - `public async Task<DocumentOutcome<PrepBriefView>> ReadLatestAsync(Guid jobDescriptionId, string? careerProfileKey, Guid? resumeVersionId, CancellationToken ct)`
  - `public async Task<DocumentOutcome<PrepBriefView>> ReadAsync(Guid id, CancellationToken ct)`
  - Shared private context loader enforces exact Global Constraints validation order and builds `PrepBriefPromptInput`/`UserContent`/`inputHash`; generate calls `ai.GenerateStructuredAsync<PrepBriefModel>(new StructuredRequest(PrepBriefPrompts.OperationId(version.Id), TaskAliases.TextReasoning, PrepBriefPrompts.SystemInstruction, userContent, PrepBriefPrompts.SchemaJson, InterviewId: null), ct)`, catches `AiException` → `DocumentOutcome<PrepBriefView>.AiFailed`, null normalization → `EvaluationErrors.AiOutputInvalid`, saves row and returns `ViewAsync`. All rows use `JsonSerializerDefaults.Web` for `Content` serialization/deserialization.
  - Progress context read with `ProgressService.GetOverviewAsync(profile.ProfileKey, ct)` and `GetSkillsAsync`; if either returns Failed/Invalid propagate its error outcome before AI call.
  - `ViewAsync` resolves job title `job.Title?.Trim()` fallback "Untitled job description", version number, optional resume/version, profile key/current published display name fallback newest `CareerProfileVersion` by `VersionNumber` desc then `PublishedAt` desc.
- `PrepBriefEndpoints.Map(IEndpointRouteBuilder app)`: `prep-briefs` group GET `/{id:guid}`; `job-descriptions` group POST `/{id:guid}/prep-briefs` with `AntiforgerySetup.Filter` and GET `/{id:guid}/prep-brief` query params. POST returns `TypedResults.Created($"/api/v1/prep-briefs/{view.Id}", view)`; GETs `Results.Ok(view)`; errors via `DocumentResults.ToHttp`.

- [ ] **Step 1: Write failing integration tests** in `PrepBriefTests(ApiFactory factory) : IAsyncLifetime` with `[Collection("api")]`; cleanup runs in this exact order: `DELETE FROM prep_briefs; DELETE FROM practice_drills; DELETE FROM skill_assessments; DELETE FROM learning_recommendation_sources; DELETE FROM learning_recommendations; DELETE FROM interview_turns; DELETE FROM interviews; DELETE FROM job_description_versions; DELETE FROM job_descriptions; DELETE FROM resume_versions; DELETE FROM resumes; DELETE FROM document_analysis_cache; DELETE FROM deletion_tombstones; DELETE FROM ai_usage_ledger; DELETE FROM audit_events;` then reset `app_settings` consent/theme and `developer_profile` fields as in `DeletionTestBase`. Add helpers:
  - `SeedInputsAsync(AppDbContext db, bool withResume = true, bool jdReady = true, bool resumeReady = true, string title = "Backend Engineer")`: insert JobDescription (`Title`, `Company = "Acme"`, active, latest 1) + JobDescriptionVersion (`RawText = "Build .NET APIs with C#."`, `AnalysisStatus = jdReady ? "completed" : "pending"`, `Analysis = jdReady ? JD_ANALYSIS_JSON : null`, ParserVersion/PromptVersion/ModelId); optional Resume (`DisplayName = "Backend CV"`, active latest 1) + ResumeVersion (`ExtractedText = "Six years of C#."`, `AnalysisStatus`, `Analysis = resumeReady ? RESUME_ANALYSIS_JSON : null`, `R2ObjectKey = $"resumes/{resumeId}/{versionId}.pdf"`, needed file fields/content type/extraction completed) returning ids/names.
  - `BriefModel()` returns `PrepBriefModel("Strong backend fit.", [new("C# and .NET", "required", "strong", "Six years of C#.", "No interview evidence yet.", "Keep the C# example ready.")], [new("Distributed systems", "high", "No report evidence yet.", "Study queues.")], [new("How do you handle retries?", "technical", "Reliability")], ["Practise retry and idempotency."])`; create `FakeAiProvider` with `ai.ModelId = "test-reasoning"` (matches `GeminiOptions.ReasoningModelId`) and `ai.Respond = _ => BriefModel()`.
  - Host: `using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage()); var (client, token) = await ApiClient.SignedInAsync(host);`
  Tests:
  - `Generate_persists_normalized_brief_and_returns_view`: POST `/api/v1/job-descriptions/{jobId}/prep-briefs` body `{ careerProfileKey = "dotnet-backend-engineer", resumeVersionId = resumeVersionId }` → 201, Location `/api/v1/prep-briefs/{id}`, view matches job id/version/title "Backend Engineer"/resume id/name/version "Backend CV"/version 1/profile key/non-empty profile display name/content fields exact; DB row `InputHash` 64 lowercase hex, `PromptVersion == "prep-brief-1"`, `ModelId == "test-reasoning"`, `Content` jsonb includes summary; `ai.Calls` single call with `TaskAlias == TaskAliases.TextReasoning`, `InterviewId == null`, `OperationId.StartsWith($"prep-brief:{versionId}:gen:")`; GET `/api/v1/prep-briefs/{id}` returns same view; nested GET with same query returns same id; GET `/api/v1/interviews` empty; no reservation ledger rows; Progress overview completedReportCount 0 and no skill_assessments.
  - `Generate_creates_new_row_each_post_and_nested_get_returns_newest`: POST twice with same inputs -> two distinct ids and DB count 2; nested GET returns second id; POST with `resumeVersionId = null` -> 201 with resume fields null; nested GET with `resumeVersionId` omitted returns that brief.
  - `Generate_matches_nested_get_and_invalidates_on_input_changes`: generate; nested GET 200 same id; run `UPDATE job_descriptions SET title = 'Staff Engineer' WHERE id = {jobId}` via `db.Database.ExecuteSqlAsync` -> nested GET 404 `PREP_BRIEF_NOT_FOUND`; restore `title = 'Backend Engineer'` -> nested GET 200 same id; run `UPDATE job_description_versions SET analysis = jsonb_set(analysis::jsonb, '{summary}', '"Changed."') WHERE id = {versionId}` -> nested GET 404; POST regenerate -> 201 new id; `UPDATE prep_briefs SET prompt_version = 'prep-brief-old' WHERE id = {newId}` -> nested GET 404 while GET by id returns 200; POST regenerate -> 201 `newestId`; `UPDATE prep_briefs SET model_id = 'other-model' WHERE id = {newestId}` -> nested GET 404 while GET by id returns 200.
  - `Validation_and_error_order_and_no_ai_on_errors`: blank careerProfileKey on unknown job -> 400 errors.careerProfileKey contains "Choose a career profile." (proves order 1 before job 404); unknown job with valid profile -> 404 `JOB_DESCRIPTION_NOT_FOUND`; unknown profile -> 404 `CAREER_PROFILE_NOT_FOUND`; consent revoked (`UPDATE app_settings SET ai_consent_at = NULL`) -> 403 `CONSENT_REQUIRED`, then restore; pending JD analysis -> 409 `PREP_BRIEF_INPUT_NOT_READY` detail; unknown resume version -> 404 `DOCUMENT_VERSION_NOT_FOUND`; pending resume analysis -> 409 same detail; assert `ai.CallCount == 0` and `PrepBriefs` count 0 after all failures; nested GET for existing brief with consent revoked still returns 200 (reading does not require consent) and nested GET with unknown job still 404 `JOB_DESCRIPTION_NOT_FOUND`.
  - `Ai_failure_and_invalid_output_write_no_row_and_retry_works`: host with `recordLedger: true`; `ai.Fail = new AiProviderUnavailableException()` POST -> 503; DB briefs 0; ledger has one row with operation prefix `prep-brief:{versionId}:gen:`; clear `ai.Fail`, `ai.Respond = _ => new PrepBriefModel(" ", [], [], [], [])` POST -> 502 `AI_OUTPUT_INVALID` detail; DB briefs 0; ledger has 2 distinct operation rows; set valid `BriefModel()` POST -> 201; DB briefs 1.
  - `Auth_and_antiforgery`: anonymous POST/GET `/prep-briefs/{id}` and nested GET -> 401; signed-in POST without X-CSRF-TOKEN -> 400; with token after seeding ready inputs -> 201; GET by id/nested without CSRF -> 200.
  - `Deleting_job_or_resume_version_or_all_data_removes_briefs`: generate with resume; in DB `await db.JobDescriptions.Where(j => j.Id == jobId).ExecuteDeleteAsync(Ct)` → `PrepBriefs` 0 (and GET by id via client -> 404 `PREP_BRIEF_NOT_FOUND`); seed again with resume + brief, then `await db.ResumeVersions.Where(v => v.Id == resumeVersionId).ExecuteDeleteAsync(Ct)` → briefs 0; seed again with resume + brief, then call `DeletionService.DeleteAllAsync(Ct)` via `host.Services.CreateScope()` with fake storage -> `PrepBriefs` 0 and JobDescriptions/Resumes 0.
- [ ] **Step 2: Run failing tests:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests"`. Expected: FAIL (service/endpoints missing).
- [ ] **Step 3: Implement service, endpoints, registrations exactly per Global Constraints.** Use `JsonSerializerDefaults.Web` for content; no logging of prompt/document content; ensure progress outcomes mapped before AI; keep read paths AsNoTracking.
- [ ] **Step 4: Run tests:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests"`. Expected: PASS.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(prep-briefs): generation and read endpoints (R2, R3, R5)"`.

---

### Task 4: Prep Brief panel component and client types

**Covers:** R6 (client component)

**Files:**
- Create: `web/src/lib/prep-briefs/types.ts`
- Create: `web/src/components/prep-briefs/prep-brief-panel.tsx`
- Create: `web/src/components/prep-briefs/prep-brief-panel.test.tsx`

**Interfaces:**
- Types file: `PrepBriefRequirement`, `PrepBriefGap`, `PrepBriefQuestion`, `PrepBriefContent`, `PrepBriefView`, `PrepBriefProfileOption { key; displayName }`, `PrepBriefResumeOption { resumeId; displayName; versionId; versionNumber; analysisStatus }` matching R3 camelCase JSON and existing `AnalysisStatus`.
- `PrepBriefPanel` props per Global Constraints; exported from `web/src/components/prep-briefs/prep-brief-panel.tsx`, `"use client"`. Uses `apiFetch`, `ApiError`, `userMessage`, `AnalysisStatus`/`Bootstrap` types, `Card`/`CardContent`/`CardHeader`/`CardTitle`, `Button`, `Loader2`/`Link`, `useEffect`/`useRef`/`useState`. Implement exact load/generate lifecycle, stale token rule, disabled precedence/copy, render sections/badges/evidence/actions/labels, practice link per Global Constraints. Use `// eslint-disable-next-line react-hooks/set-state-in-effect` only if the existing lint rule requires it for synchronous state setup inside the load effect.

- [ ] **Step 1: Write failing component tests** in `prep-brief-panel.test.tsx` with `// @vitest-environment jsdom`; mock `@/lib/api/client` `{ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }`, `apiFetchMock = vi.mocked(apiFetch)`. Helper `view(overrides)`, `props(overrides)` defaults: job id "job-1", version id "version-1", updatedAt "2026-12-16T00:00:00Z", analysisStatus "completed", title/company, textDirty false, consent current, profiles `[dotnet, ai]`, resumes `[cvCompleted, cvUnanalysed]`, defaultCareerProfileKey "dotnet-backend-engineer". Tests:
  - `loads_existing_brief_and_renders_all_sections`: mock GET resolves view with two requirements (one strong/required with evidence, one partial/nice_to_have), one gap high, one technical + one behavioral question, two actions; render; waitFor heading "Requirement match"; assert GET called with `/api/v1/job-descriptions/job-1/prep-brief?careerProfileKey=dotnet-backend-engineer&resumeVersionId=resume-version-1`; assert summary, requirement text, "Required"/"Strong", "Nice-to-have"/"Partial", evidence prefixes/texts, gap "High"/why/action, question texts/kinds/focus, actions, "Regenerate prep brief" button, practice link href `/interviews/new?profile=dotnet-backend-engineer&jd=job-1&resume=resume-1`.
  - `empty_state_and_generate_posts_and_renders_result`: render with `props({ resumes: [] })` so the default resume is "No resume"; GET rejects `new ApiError(404, "Prep brief not found.", "PREP_BRIEF_NOT_FOUND")`; await "No prep brief yet. Generate one for this job description."; click "Generate prep brief" with POST resolving a no-resume view -> expect POST `/api/v1/job-descriptions/job-1/prep-briefs` `{ method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ careerProfileKey: "dotnet-backend-engineer", resumeVersionId: null }) }`; assert result rendered and button "Regenerate prep brief".
  - `generate_failure_shows_alert_and_re_enables`: GET 404, POST rejects `new Error("offline")` -> alert "Couldn't generate the prep brief. Try again."; button enabled; brief still empty state.
  - `disabled_precedence_and_messages`: separate renders/cleanup: consent outdated → button disabled + copy + link `/settings#privacy`; JD analysis pending → "Analyse the job description first."; textDirty true → "Save or discard the job description text before generating a prep brief."; resume unanalysed selected → "Analyse the selected resume first."; no profiles → "No active Career Profile is available to generate a prep brief." and no Generate button; ensure no GET issued when JD analysis pending.
  - `generate_busy_blocks_duplicate_clicks_and_disables_selects`: GET 404, POST pending promise; click Generate; await button "Generating…" disabled/aria-busy true, both select disabled; click again -> POST called once.
  - `selection_and_job_input_changes_increment_token_and_clear_stale_brief`: initial GET resolves brief A (make deferred promise); change Career Profile before A resolves -> new GET resolves brief B; resolve A afterward; assert B shown, A not shown; also rerender with new `jobTitle`/`jobVersionId` triggers brief cleared + GET with new query; rerender with `jobAnalysisStatus="pending"` clears brief, no extra GET.
  - `generate_discards_response_when_inputs_change_and_re_enables`: GET 404; POST deferred; click Generate; rerender with new jobTitle while generating; resolve POST with old brief; assert old brief not shown, button no longer "Generating…" and not disabled (re-enabled); no stuck busy.
  - `changing_selection_skips_get_when_analysis_incomplete`: select unanalysed resume option -> brief cleared, no new GET, disabled message shown.
- [ ] **Step 2: Run failing tests:** from `web/`, `npx vitest run src/components/prep-briefs/prep-brief-panel.test.tsx`. Expected: FAIL.
- [ ] **Step 3: Implement types and panel per Global Constraints.** Keep all polling/state clean; use accessible `<label htmlFor>` for selects; no raw enum text in DOM (human labels); do not log.
- [ ] **Step 4: Run tests + typecheck:** `npx vitest run src/components/prep-briefs/prep-brief-panel.test.tsx`, `npx tsc --noEmit`. Expected: PASS/clean; run `npm run lint`.
- [ ] **Step 5: Commit:** `git add web/src && git commit -m "feat(web): add prep brief panel component (R6)"`.

---

### Task 5: Job Description page and detail wiring

**Covers:** R6 (page integration)

**Files:**
- Modify: `web/src/app/(app)/job-descriptions/[id]/page.tsx`
- Modify: `web/src/components/documents/job-description-detail.tsx`
- Modify: `web/src/components/documents/job-description-detail.test.tsx` (keep existing tests green; add panel placement/optional props test)
- Create: `web/src/app/(app)/job-descriptions/job-description-detail-page.test.tsx`

**Interfaces:**
- `JobDescriptionPage` additional parallel fetches:
  - `profiles = serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles").catch(() => [])`
  - `resumeSummaries = serverApiJson<ResumeSummary[]>("/api/v1/resumes").catch(() => [])`
  - `developerProfile = serverApiJson<{ defaultCareerProfileKey?: string | null }>("/api/v1/developer-profile").catch(() => null)`
  - after Promise.all, for each active resume summary (`status === "active"`) fetch `serverApiJson<ResumeDetail>(`/api/v1/resumes/${summary.id}`).catch(() => null)`; map non-null details to `PrepBriefResumeOption { resumeId: detail.id, displayName: detail.displayName, versionId: detail.latestVersion.id, versionNumber: detail.latestVersion.versionNumber, analysisStatus: detail.latestVersion.analysisStatus }`; map profiles to `PrepBriefProfileOption`; pass `profiles`, `resumes`, `defaultCareerProfileKey` to `JobDescriptionDetail`.
- `JobDescriptionDetail` props add optional `profiles?: PrepBriefProfileOption[]`, `resumes?: PrepBriefResumeOption[]`, `defaultCareerProfileKey?: string | null` (default `[]`/`[]`/`null` so existing call sites/tests compile). Render `<PrepBriefPanel ... />` after the Analysis `Card` and before the Danger zone, passing `jobDescriptionId={job.id}`, `jobVersionId={job.latestVersion.id}`, `jobAnalysisUpdatedAt={job.latestVersion.updatedAt}`, `jobAnalysisStatus={job.latestVersion.analysisStatus}`, `jobTitle={job.title ?? ""}`, `jobCompany={job.company ?? ""}`, `textDirty={textDirty}`, `aiConsentState`, plus the three new props. With default empty profiles the panel renders its no-profile state and makes no network request, so existing tests stay isolated.

- [ ] **Step 1: Write failing wiring tests.**
  - In `job-description-detail.test.tsx`: mock `@/components/prep-briefs/prep-brief-panel` to render `<div data-testid="prep-brief-panel" data-job-version={jobVersionId} data-dirty={String(textDirty)} />`; add tests `renders_prep_brief_panel_after_analysis_card_with_job_inputs` (props title/version/analysisUpdatedAt/analysisStatus/title/company/textDirty passed; panel appears after Analysis in DOM) and `panel_hidden_or_no_profile_state_without_profiles` (if real panel unmocked elsewhere uses no fetch; keep mock test focused). Existing tests use `apiFetch` mock; with panel mocked no extra calls.
  - New `job-description-detail-page.test.tsx` (`// @vitest-environment jsdom`) mocking `next/headers`, `next/navigation` (`redirect`, `notFound` throwing markers, `useRouter`), `@/lib/api/server-fetch` and `@/lib/api/client`; setup `serverApiJsonMock` by path returning job detail (completed), catalogue, bootstrap, profiles `[dotnet]`, resume summaries `[active resume]`, developer profile `{ defaultCareerProfileKey: "dotnet-backend-engineer" }`, resume detail with latest version; mock `apiFetch` (panel GET) reject 404 `PREP_BRIEF_NOT_FOUND`. Tests: `renders_job_page_with_prep_brief_options` (asserts all fetch paths called, page renders job title/Analysis and PrepBriefPanel with selects/options defaulted, empty state shown), `tolerates_profile_resume_and_default_profile_fetch_failures` (those calls reject -> page still renders JobDescriptionDetail and no-profile panel message/no crash), `redirects_unauthenticated_and_not_found_on_404` (existing error guard paths).
- [ ] **Step 2: Run failing tests:** `npx vitest run src/components/documents/job-description-detail.test.tsx "src/app/(app)/job-descriptions/job-description-detail-page.test.tsx"`. Expected: FAIL.
- [ ] **Step 3: Implement page fetches/option mapping and detail props/panel placement.** Ensure unsaved text changes update `textDirty` passed to panel; title/company props read live from `job` state.
- [ ] **Step 4: Run tests + typecheck/lint:** `npx vitest run src/components/documents/job-description-detail.test.tsx "src/app/(app)/job-descriptions/job-description-detail-page.test.tsx" src/components/prep-briefs/prep-brief-panel.test.tsx`, `npx tsc --noEmit`, `npm run lint`. Expected: PASS/clean.
- [ ] **Step 5: Commit:** `git add web/src && git commit -m "feat(web): surface prep briefs on job description page (R6)"`.

---

### Task 6: Documentation updates

**Covers:** R7

**Files:**
- Modify: `docs/API_SPEC.md` (add Prep Briefs section with three routes, body/query/view shapes, error codes/order, matching/hash rules, prompt/fence/validation bounds, consent not required on reads, isolation/cascade; add `PREP_BRIEF_NOT_FOUND` and `PREP_BRIEF_INPUT_NOT_READY` to error list)
- Modify: `docs/DATABASE_SCHEMA.md` (bump schema version 1.6, add Prep briefs entity group/table bullet/relationship/index bullet)
- Modify: `docs/database/schema.sql` (add `prep_briefs` DDL and four indexes/FKs matching migration)
- Modify: `docs/SECURITY_PRIVACY.md` §5 (name Prep Brief inputs under existing AI Consent categories; state version `2026-12-10` unchanged)
- Modify: `docs/DECISION_LOG.md` (append D-070 Prep Briefs row per R7)
- Verify `GLOSSARY.md` has exactly one `**Prep Brief**:` entry (no duplicate).

- [ ] **Step 1: Update docs to exact code/schema/spec facts.**
- [ ] **Step 2: Verify:** `Select-String -Path docs/API_SPEC.md,docs/DATABASE_SCHEMA.md,docs/database/schema.sql,docs/SECURITY_PRIVACY.md,docs/DECISION_LOG.md,GLOSSARY.md -Pattern 'Prep Brief|prep_briefs|prep-briefs|PREP_BRIEF|D-070'` shows each expected entry; `(Select-String -Path GLOSSARY.md -Pattern '^\*\*Prep Brief\*\*:').Count` equals 1.
- [ ] **Step 3: Commit:** `git add docs GLOSSARY.md && git commit -m "docs(prep-briefs): document API, schema, privacy and decision (R7)"`.

---

## Execution Finish

After all tasks, run full gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Dispatch the separate whole-feature code reviewer with BASE = the `spec(prep-briefs): approved` commit and the spec as requirements; fix Critical/Important findings test-first. Reconcile Rulings in the spec per the Finish line, then run a fresh same-model effectiveness evaluator against the 9.5/10 goal.
