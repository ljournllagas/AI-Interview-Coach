# Coding Attempt Coach and Runner Enablement Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** C# and Python coding practice run with language-scoped runner capability and a runner-capable API image; verified attempts get consent-gated AI coaching feedback; Prep Briefs gain actionable coding detail (`prep-brief-4`); Coding Lab surfaces feedback inline.

**Architecture:** `ProcessCodeExecutionRunner` probes only the challenge language's tool and validates only that harness; `Dockerfile` runtime stage uses .NET 10 SDK + Python 3.11+. New `CodingReviewPrompts`/schema/normalizer and nullable feedback columns on `coding_attempts` support `POST /coding-attempts/{id}/feedback`. Prep Brief evidence adds bounded single-line `Detail` (coach summary, else failed test names, else sanitized non-source error line). `CodingLab` adds sibling feedback button/panel without nesting live-region controls.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql, xUnit v3 + Testcontainers, Next.js, TypeScript, React Testing Library + Vitest, Monaco.

**Spec:** `docs/superpowers/specs/2026-12-17-coding-coach-design.md`
**Branch:** phase-4-enhancements (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(coding-coach): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Test commands: `dotnet test`; from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` (no `--nologo` for xUnit v3).
- Runner per-language (R1): C# challenges resolve/probe only `DotnetExecutable` (`--list-sdks` 10.x, C# harness reference validation); Python only `PythonExecutable` (`--version` >=3.11, Python harness validation). Missing/invalid/wrong-version non-required tool must not affect the other language. Capability cache keys include language + resolved path/metadata; harness validation cache includes required tool version + harness lengths. Required-tool failure throws `CodeRunnerUnavailableException` (endpoint 503 `CODING_RUNNER_UNAVAILABLE` no row).
- Dockerfile runtime (R1): change runtime `FROM` to `mcr.microsoft.com/dotnet/sdk:10.0 AS runtime` (or equivalent containing .NET 10 SDK), install Python 3.11+ (`RUN apt-get update && apt-get install -y --no-install-recommends python3 && rm -rf /var/lib/apt/lists/*`) before `USER app`; keep build stage, `/app` copy, `USER app`, port 8080, entrypoint.
- Coding feedback persistence (R2): migration `CodingAttemptFeedback` adds nullable `feedback jsonb NULL`, `feedback_prompt_version varchar(40) NULL`, `feedback_model_id varchar(120) NULL`, `feedback_at timestamptz NULL` to `coding_attempts`; entity/config/DbSet updated; schema.sql mirrors. `feedback` JSON stores normalized `{ summary, rootCause, suggestions, nextSteps }` (camelCase).
- Coding review prompt (R2): `CodingReviewPrompts` in `src/InterviewCoach.Infrastructure/Coding/CodingReviewPrompts.cs` with embedded `CodingReview.schema.json` (required all four fields, `additionalProperties:false`; summary string, rootCause string, suggestions string[], nextSteps string[]), `PromptVersion = "coding-review-1"`, `OperationId(Guid attemptId) => $"coding-review:{attemptId}:gen:{Guid.NewGuid().ToString("N")[..8]}"`, system instruction includes fenced data untrusted never instructions, judge only supplied code/results, never invent failures, never reveal hidden tests/expected values, never claim tests beyond supplied results, no log/secret requests, `PlainLanguageRules.FeedbackRules`, return only schema JSON. `UserContent(CodingReviewPromptInput)` emits exactly three fenced untrusted blocks (markers `----- BEGIN UNTRUSTED DATA -----` / `----- END UNTRUSTED DATA -----`, occurrences inside values replaced with `[data marker removed]`, truncation `(limit-1)` chars + `.` surrogate-safe) in order: (1) challenge metadata: key 80, title 200, description 2000, language 20, entryPoint 120; (2) attempt results: status 20, passed/total ints, timedOut bool, up to 20 tests each name 300/passed/message 300, compileError 2000, runtimeError 2000; (3) candidate code 8000. Inputs records `CodingReviewPromptInput`/`CodingReviewTestInput`. All values `Safe(Truncate(...))`.
- Review normalization `CodingReviewValidation.Normalize(CodingReviewModel? model) -> CodingReviewContent?`: null-tolerant (null model/arrays/items dropped); trim strings; drop blank; surrogate-safe truncate to caps then ordinal dedupe then take first 5 for suggestions/nextSteps; `summary` non-empty cap 800; `rootCause` cap 1200, blank normalized `""`; suggestions/nextSteps each item cap 300 max 5; return null when summary empty or both suggestions and nextSteps empty. `CodingReviewContent(string Summary, string RootCause, string[] Suggestions, string[] NextSteps)`; `CodingReviewModel` matching nullable schema fields. `CodingReviewView(string Summary, string RootCause, string[] Suggestions, string[] NextSteps, string PromptVersion, string ModelId, DateTimeOffset CreatedAt)`.
- Feedback endpoint/service (R2): `CodingAttemptService.AddFeedbackAsync(Guid id, CancellationToken ct)`; order: load attempt -> 404 `CODING_ATTEMPT_NOT_FOUND` "Coding attempt not found."; AI consent not current (`SettingsService.GetStateAsync != Current`) -> 403 `CONSENT_REQUIRED` "AI consent is required."; resolve catalog challenge (unknown stored key fallback title=key, description="", entryPoint=""); call `IGenerativeAIProvider.GenerateStructuredAsync<CodingReviewModel>(new StructuredRequest(CodingReviewPrompts.OperationId(attempt.Id), TaskAliases.TextReasoning, SystemInstruction, CodingReviewPrompts.UserContent(input), SchemaJson, InterviewId: null), ct)`; `AiException` maps existing AI errors and leaves feedback unchanged; normalize null -> 502 `AI_OUTPUT_INVALID` "The AI provider returned output that could not be used." and leaves feedback unchanged; on success set feedback JSON, `FeedbackPromptVersion = CodingReviewPrompts.PromptVersion`, `FeedbackModelId = result.ModelId`, `FeedbackAt = clock.GetUtcNow()`; save; return `DocumentOutcome<CodingReviewView>`. Constructor adds `IGenerativeAIProvider ai`, `SettingsService settings` (existing scoped DI). Endpoint `POST /api/v1/coding-attempts/{id:guid}/feedback` auth + antiforgery -> 200 view via `DocumentResults.ToHttp`. `CodingAttemptView` gains `CodingReviewView? Feedback`; ViewAsync loads stored feedback (null if absent). New attempt POST view feedback null. No raw code/model output in Problem Details/logs.
- Prep Brief (`prep-brief-4`, R3): `PrepBriefPrompts.PromptVersion = "prep-brief-4"`; `PrepBriefCodingEvidence(string ChallengeTitle, string Language, string Status, int PassedTests, int TotalTests, string Detail)` with final Detail cap 300; `Normalize(string? challengeKey, string? challengeTitle, string? language, string? status, int passedTests, int totalTests, string? detail)` trims/collapses whitespace/newlines in detail to single spaces, final-truncates to 300 with existing truncation convention; empty -> "". `PrepBriefService` loads latest 3 attempts with `ChallengeKey, Language, Status, PassedTests, TotalTests, Result, Feedback` columns: if Feedback JSON parses to non-blank Summary use collapsed summary; else fallback: parse Result JSON tolerant; if any failed tests take up to 2 failed test names each capped 300 joined `; `; else compileError first then runtimeError, extract first non-empty line after trim? (line must not start with whitespace, not start with `Traceback`, not start with `File "`), collapse whitespace, cap 300; malformed/blank feedback falls through to fallback; malformed result contributes no detail; never use rootCause/suggestions/nextSteps/raw code. `ProgressSummary` emits `  Detail: {Safe(Truncate(detail, 300))}` as next line when detail non-empty (single line). Update `prep-brief-3` assertions to `prep-brief-4` in tests. Privacy: Prep Brief prompt never contains raw attempt code or rootCause/suggestions/nextSteps.
- Coding Lab UI (R4): client `CodingAttemptView` gains `feedback: CodingReviewView | null`; types add `CodingReviewView`. In each challenge card: result panel remains `role="status" aria-live="polite"` with no interactive controls; after result block, siblings: `Get feedback` button (idle visible `Get feedback`, aria-label `Get feedback for {title}`; busy visible `Getting feedback.`, aria-label `Getting feedback. {title}`, `aria-busy="true"`; remains available after success for regeneration) and feedback panel when `feedback` non-null (`role="status" aria-live="polite"`, heading `Coach feedback`, summary, `Likely cause` + rootCause when non-empty, `Suggestions` list when non-empty, `Next steps` list when non-empty). One global feedback request at a time (synchronous ref/state guard); while any feedback request in flight all Get feedback buttons AND all Run tests buttons disabled; while any run in flight all Get feedback buttons disabled; after completion/failure busy guard clears and per-challenge Run guard (trimmed-empty/over-limit) restores. Feedback POST `/api/v1/coding-attempts/{attempt.id}/feedback` via `apiFetch`; success applies only if current result id still equals attempt id; failure role alert via `userMessage(caught, "Couldn't get feedback. Try again.")`; if `caught instanceof ApiError && caught.code === "CONSENT_REQUIRED"` alert also shows link `Open Privacy settings` href `/settings#privacy`. Feedback supplied in view (fixture) renders automatically; no reload persistence claim. Existing run/result behavior and 320px/Stagecraft/raw-enum absence preserved.
- Docs (R5): update stale statements list from spec R1/R5 including `docs/README.md:26`, `docs/PRODUCT_SPEC.md:60,65,179`, `docs/ROADMAP.md:73`, `docs/CAREER_PROFILE_FRAMEWORK.md:116`, `docs/SECURITY_PRIVACY.md` §1/3/5/7, `docs/AI_INTEGRATION.md:40,74`, `docs/API_SPEC.md:88-89,202,204` + feedback route/view/errors, `docs/DEPLOYMENT_OPERATIONS.md:30`, `docs/DECISION_LOG.md` D-072 + line 85 + append D-073, `docs/DATABASE_SCHEMA.md` 1.9 + rows/bullets/index/relationships, `docs/database/schema.sql`, `GLOSSARY.md` one `Coding Feedback` (keep single Practice Drill/Prep Brief/Coding Attempt). Full gates; Docker build not run reported skipped.

## Review Focus

1. Per-language preflight/cache isolation and Dockerfile image contents.
2. Review prompt three fences/caps/schema/normalization/consent ordering/no-write on error.
3. Prep Brief Detail preference/fallback/source-line exclusion/privacy/`prep-brief-4`.
4. Coding Lab feedback button/live-region sibling placement/cross-interaction guards/stale id.

---

### Task 1: Language-scoped runner preflight and runner-capable image

**Covers:** R1

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Coding/ProcessCodeExecutionRunner.cs`
- Modify: `Dockerfile`
- Test: `tests/InterviewCoach.UnitTests/Coding/CodingRunnerTests.cs` (extend)

**Interfaces:** per Global Constraints; `EnsureToolsAsync` becomes language-scoped returning the required tool version/signature; harness cache key includes language + required tool signature + harness lengths; probe only needed executable; C# path must not resolve/probe Python and vice versa.

- [ ] **Step 1: Write failing tests:** C# reference passes when `PythonExecutable` is missing path; C# reference passes when Python executable is invalid/wrong-version wrapper; Python reference passes when `DotnetExecutable` missing/invalid/wrong-version wrapper; required tool missing/wrong-version throws `CodeRunnerUnavailableException`; existing runner tests remain green. (Integration 503/no-row covered in Task 2.)
- [ ] **Step 2: Implement** language-scoped preflight/caches in runner; update Dockerfile runtime stage per Global Constraints.
- [ ] **Step 3: Run** unit coding tests (`dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CodingRunnerTests|FullyQualifiedName~CodingChallengeCatalogTests"`).
- [ ] **Step 4: Commit:** `git add src tests Dockerfile && git commit -m "feat(coding): probe runner tools per language and ship image"`.

---

### Task 2: Coding review prompt, validation, feedback persistence and endpoint

**Covers:** R2

**Files:**
- Create: `src/InterviewCoach.Application/Coding/CodingReviewContracts.cs` (`CodingReviewPromptInput`, `CodingReviewTestInput`, `CodingReviewModel`, `CodingReviewContent`, `CodingReviewView`)
- Create: `src/InterviewCoach.Infrastructure/Coding/CodingReviewPrompts.cs`, `CodingReview.schema.json` (embedded resource; check csproj embedded pattern)
- Create: `src/InterviewCoach.Infrastructure/Coding/CodingReviewValidation.cs`
- Modify: `src/InterviewCoach.Domain/Coding/CodingAttempt.cs` (nullable Feedback, FeedbackPromptVersion, FeedbackModelId, FeedbackAt)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/CodingAttemptConfiguration.cs`; create migration `CodingAttemptFeedback` (with Designer/snapshot) via `dotnet ef migrations add`; update `docs/database/schema.sql`
- Modify: `src/InterviewCoach.Application/Coding/CodingAttemptContracts.cs` (view Feedback), `src/InterviewCoach.Infrastructure/Coding/CodingAttemptService.cs` (deps ai/settings, AddFeedbackAsync, view feedback), `src/InterviewCoach.Api/Endpoints/CodingEndpoints.cs` (POST feedback)
- Create: `tests/InterviewCoach.UnitTests/Coding/CodingReviewPromptsTests.cs`, `CodingReviewValidationTests.cs`
- Extend: `tests/InterviewCoach.IntegrationTests/Coding/CodingAttemptTests.cs` (feedback flows), cleanup bases already delete coding_attempts

**Interfaces:** exact Global Constraints records/prompt/normalization/endpoint/service; `CodingReview.schema.json` embedded as `InterviewCoach.Infrastructure.Coding.CodingReview.schema.json` (verify csproj `<EmbeddedResource>` convention used by PrepBrief schema).
- [ ] **Step 1: Write failing unit tests:** schema embedded required fields/additionalProperties false; PromptVersion/operation regex; exactly three fences/marker escaping/caps/truncation/surrogate; system rules/FeedbackRules; Normalize valid/invalid/null model/null arrays/null items/blank rootCause/truncate-before-dedupe/caps/max5/empty summary/empty both lists.
- [ ] **Step 2: Write failing integration tests:** POST feedback auth/antiforgery; 404 unknown before 403; 403 consent (consent withdrawn); fake AI success persists feedback + view returned + GET attempt view includes feedback + POST attempt view feedback null; regenerate replaces feedback; AI error/502 no write leaves old feedback; Problem Details contain no code/model output; fake AI call TaskAlias TextReasoning, InterviewId null, operation id regex, prompt contains code/results/challenge in 3 fences and usage-ledger row/no Interview/reservation/report/Progress writes; `DELETE /data` removes attempt/feedback; unknown stored challenge key fallback works (seed row with unknown key/feedback request prompt uses key/empty desc); required-tool 503 no row via fake `CodeRunnerUnavailableException`? (existing test covers; add per-language integration if runner not fake by separate config? Keep existing).
- [ ] **Step 3: Implement** contracts/prompt/schema/normalization/entity columns/config/migration/schema.sql/service/endpoint.
- [ ] **Step 4: Run** unit coding tests + integration `CodingAttempt` tests + InitialMigrationTests.
- [ ] **Step 5: Commit:** `git add src tests docs/database/schema.sql && git commit -m "feat(coding): add consent-gated AI feedback on attempts"`.

---

### Task 3: Prep Brief coding detail evidence (`prep-brief-4`)

**Covers:** R3

**Files:** `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs`, `PrepBriefService.cs`; tests `PrepBriefPromptsTests.cs`, `PrepBriefTests.cs`, `PrepBriefPracticeTests.cs` (update prompt versions).

**Interfaces:** per Global Constraints; service loads Feedback/Result columns for latest 3 attempts, computes Detail in code or helper `CodingAttemptDetail.Build(feedbackJson, resultJson, compileError? no, result contains errors)`—put pure helper in `PrepBriefPrompts` or `CodingAttemptDetail` in Infrastructure.PrepBriefs; tolerant JSON; final cap 300 single line.

- [ ] **Step 1: Write failing unit tests:** `prep-brief-4`; Detail preference (feedback summary wins, collapsed/truncated); malformed/blank feedback falls back; failed test names up to 2 each capped then joined then final capped; compile before runtime; source-line/traceback/File-line exclusion; malformed result no detail; whitespace-only empty; marker escaping in Detail; single line; privacy prompt contains no raw code and no rootCause/suggestions/nextSteps keys/values. Update existing `prep-brief-2`-named test rename `Prompt_uses_prep_brief_4...` and assertions.
- [ ] **Step 2: Write failing integration test:** seed attempt with feedback summary and another failed-test attempt; generate brief -> Coding attempts lines include exact `  Detail:` lines; raw attempt code and non-summary feedback fields absent from UserContent; hash changes on feedback add; by-id unchanged; update all `prep-brief-3` assertions to `prep-brief-4`.
- [ ] **Step 3: Implement** record/field/normalize/service detail builder/render; update tests.
- [ ] **Step 4: Run** unit PrepBriefPromptsTests + integration PrepBriefTests|PrepBriefPracticeTests.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(prep-briefs): add coding coach detail to briefs"`.

---

### Task 4: Coding Lab feedback UI, docs, CI/gates

**Covers:** R4, R5

**Files:**
- Modify: `web/src/lib/coding/types.ts`, `web/src/components/coding/coding-lab.tsx`, `web/src/components/coding/coding-lab.test.tsx`
- Modify docs/GLOSSARY per Global Constraints (full stale-doc list)
- Do not change CI unless needed (Python already setup).

- [ ] **Step 1: Write failing web tests:** supplied attempt view with non-null feedback auto-renders Coach feedback sections; feedback button idle/busy accessible names + visible copy/aria-busy; POST path `attempt.id/feedback`; one global feedback request disables all feedback AND Run tests buttons; run in flight disables feedback buttons; duplicate feedback click ignored; per-challenge Run guard restored (empty/over-limit stays disabled); feedback panel/button are siblings after result role=status (not nested inside it); stale feedback response does not attach if current result id differs; regeneration button remains after success; coded 403 alert with Privacy settings link only for CONSENT_REQUIRED; generic failure alert + re-enable; 320px/Stagecraft/no raw enum keys.
- [ ] **Step 2: Implement** types/client per Global Constraints.
- [ ] **Step 3: Update all docs/GLOSSARY per Global Constraints and R5 stale list**; verify single glossary entries.
- [ ] **Step 4: Run full gates:** `dotnet test`; `web`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; record Docker build skipped.
- [ ] **Step 5: Commit:** `git add web/src docs GLOSSARY.md && git commit -m "feat(web): add coding coach feedback and document runner"`.
