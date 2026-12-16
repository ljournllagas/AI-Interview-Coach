# Verified Coding Practice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Add a Coding Lab with four server-owned C#/Python challenges, real hidden-test execution through a bounded process runner, immutable coding attempts with previous-attempt summaries, Prep Brief `prep-brief-3` coding evidence, and full docs.

**Architecture:** Static `CodingChallengeCatalog` holds public metadata, starter code, hidden harnesses, reference solutions and test names. `ProcessCodeExecutionRunner` preflights tools/harness, runs candidate code in a temp dir with scrubbed env, one total timeout, bounded output and nonce result protocol, and classifies compile/runtime/timeout/unavailable outcomes. `CodingAttemptService` persists immutable `coding_attempts` rows and exposes challenge/attempt endpoints. Prep Brief evidence reads recent attempt columns. A new Coding Lab page reuses extended Monaco `CodeEditor` for C# and Python.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql, xUnit v3 + Testcontainers, Next.js App Router, TypeScript, React Testing Library + Vitest, Monaco.

**Spec:** `docs/superpowers/specs/2026-12-17-verified-coding-practice-design.md`
**Branch:** phase-4-enhancements (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(verified-coding): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- Glossary terms: **Coding Attempt**, **Practice Drill**, **Prep Brief**, **Job Description**, **Resume**, **Career Profile**, **Progress**. Add exactly one `Coding Attempt` entry; keep one each of `Practice Drill` and `Prep Brief`. No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy.
- Catalog (`InterviewCoach.Application.Coding`): separate records `CodingChallenge(string Key, string Title, string Language, string CareerProfileKey, string CareerProfileDisplayName, string Description, string StarterCode, string EntryPoint)` and `CodingChallengeHarness(string FileName, string EntryPoint, IReadOnlyList<string> TestNames, string Source, string ReferenceSolution)`. Public response record `CodingChallengeView` has `key,title,language,careerProfileKey,careerProfileDisplayName,description,starterCode`; harness/entryPoint/testNames/reference never returned. Keys/roles/display names/languages/tests: `distinct-in-order` csharp dotnet-backend-engineer `.NET Backend Engineer` 4 tests `Solution.DistinctInOrder(int[] values)` (null ArgumentNullException, empty -> `[]`, duplicates first-seen order, starter contains `class Solution` + exact signature); `chunk-by-size` csharp dotnet-backend-engineer `.NET Backend Engineer` 4 tests `Solution.ChunkBySize(int[] values, int size)` (size<=0 ArgumentException, null ArgumentNullException, empty -> empty list, chunks preserve order, starter contains `class Solution` + exact signature); `top-k-tokens` python ai-engineer `AI Engineer` 4 tests `top_k_tokens(text, k)` (lowercase, `re.findall("[a-z0-9]+", text.lower())`, count desc then token asc, empty/k<=0 -> [], k>distinct -> all); `merge-intervals` python ai-engineer `AI Engineer` 4 tests `merge_intervals(intervals)` (list of `(start,end)` tuples sorted by start/end, merge when next_start <= current_end, empty -> [], returns tuples). Public order careerProfileKey then key (`ai-engineer` first). Tests/harness never returned by API.
- Runner records (`InterviewCoach.Application.Coding`): `CodeExecutionStatus` (`Passed`, `Failed`, `CompileError`, `RuntimeError`, `Timeout`); `CodeExecutionRequest(string ChallengeKey, string Code)` (no language); `CodeTestResult(string Name, bool Passed, string Message)`; `CodeExecutionResult(CodeExecutionStatus Status, int PassedTests, int TotalTests, IReadOnlyList<CodeTestResult> Tests, string? CompileError, string? RuntimeError, bool TimedOut)`; `ICodeExecutionRunner.RunAsync(CodeExecutionRequest, CancellationToken)`. `CodingRunnerOptions` (`DotnetExecutable`, `PythonExecutable`, `TimeoutSeconds` default 30 valid 1-120; invalid fails startup via options validation); config keys `CodingRunner:DotnetExecutable`, `CodingRunner:PythonExecutable`, `CodingRunner:TimeoutSeconds`; default Python `python3` Unix / `python` Windows. Register runner + service scoped (or singleton with cache) and `CodingEndpoints.Map(app)` in `Program.cs`.
- Runner behavior: resolve executables to absolute paths before clearing env; preflight capability (`dotnet --list-sdks` contains `10.`, Python `--version` >=3.11) and harness reference validation cached per executable/tool version/process lifetime with cache-miss bounded by `min(5s, remaining timeout)` linked to cancellation; failures throw `CodeRunnerUnavailableException` -> 503 and no row; cancellation propagates no row. C# temp dir: `Runner.csproj` (`net10.0`, Exe, no packages), `Solution.cs` candidate, `Harness.cs` trusted; `dotnet build` then `dotnet <dll>`; Python temp dir: `solution.py` candidate, `harness.py`; `python -m py_compile solution.py` first (SyntaxError/IndentationError -> compile_error sanitized line/message), then run harness. Harness gets nonce + result path inside temp dir as args; writes `{ nonce, expected, tests: [{ name, passed, message }] }`; validate nonce, expected count, exact test names/order, passing messages empty, failing messages non-empty controlled. No shell/packages; env allowlist exactly spec R2; one total timeout covers build+run; kill process tree; async drain output UTF-8 replacement, retain max 10,000 UTF-8 bytes trimming at code-point boundary, then surrogate-safe string truncation; temp dir deleted finally. Status/error-field semantics exact spec R2. Diagnostics sanitize temp paths to `solution`, never show harness filename/source/hidden inputs/expected; Python tracebacks only candidate frames; Python candidate syntax = compile_error; C# ordinary CS diagnostics (including harness-referenced due to missing/renamed candidate class/method/signature/namespace) = compile_error with generic "Solution could not be compiled." for harness-referenced; SDK/MSBuild/tool/infrastructure signatures = 503; harness/reference validation/preflight failure = 503. Candidate code never logged.
- Persistence (`coding_attempts`): exact spec R3 columns/checks/indexes: `ck_coding_attempts_language`, `ck_coding_attempts_status`, `ck_coding_attempts_counts`, `ix_coding_attempts_profile_created_at (career_profile_key, created_at DESC, id DESC)`, `ix_coding_attempts_challenge_profile_created_at (career_profile_key, challenge_key, created_at DESC, id DESC)`. EF entity `InterviewCoach.Domain.Coding.CodingAttempt`, configuration, DbSet, migration `CodingAttempts`, schema.sql exact named checks/indexes. `DELETE /data` explicitly deletes coding_attempts in `DeletionService.DeleteAllAsync` same transaction.
- API (`CodingEndpoints`): `GET /api/v1/coding-challenges` auth, bare array `CodingChallengeView[]`; `POST /api/v1/coding-attempts` auth+antiforgery body `{ challengeKey, code }`: blank trimmed challengeKey -> 400 field `challengeKey` "Choose a coding challenge."; unknown -> 404 `CODING_CHALLENGE_NOT_FOUND` "Coding challenge not found."; trimmed code empty or trimmed length > 20,000 -> 400 field `code` "Write between 1 and 20,000 characters."; missing/null fields service validation; non-string/malformed/empty body framework 400; no AI consent; store trimmed code; status from runner. Runner `CodeRunnerUnavailableException` is caught by `CodingAttemptService` (returns failed outcome) / `CodingEndpoints` and mapped to ProblemDetails 503 code `CODING_RUNNER_UNAVAILABLE` detail "The code runner is unavailable. Try again." with no row stored; do not rely on an unhandled exception. Persistent/API status strings are explicit lowercase snake_case strings `passed|failed|compile_error|runtime_error|timeout` (view records use `string Status` produced by a single mapping helper from `CodeExecutionStatus`; never serialize the enum directly and never rely on global camelCase converter which would emit compileError/runtimeError); `result` jsonb shape `{ status, passedTests, totalTests, tests, compileError, runtimeError, timedOut }` with explicit string status; 201 + Location `/api/v1/coding-attempts/{id}` + view. Service interface: `CodingAttemptService.SubmitAsync(CodingAttemptInput input, CancellationToken ct)` and `ReadAsync(Guid id, CancellationToken ct)` returning outcome records that endpoints map with `DocumentResults.ToHttp`; cancellation propagates `OperationCanceledException` and writes no row. View `{ id, challengeKey, challengeTitle, language, careerProfileKey, status, passedTests, totalTests, tests, compileError, runtimeError, timedOut, createdAt, previousAttempt }`; `code` never in view; `challengeTitle` fallback challengeKey; `previousAttempt` newest other row same `(challenge_key, career_profile_key)` excluding this id ordered createdAt desc then id desc, summary `{ id, status, passedTests, totalTests, createdAt }` or null. `GET /api/v1/coding-attempts/{id:guid}` auth returns view or 404 `CODING_ATTEMPT_NOT_FOUND` "Coding attempt not found."; malformed non-guid returns framework 404 (no coded body assertion).
- Prep Brief (`prep-brief-3`): add `PrepBriefCodingEvidence(string ChallengeTitle, string Language, string Status, int PassedTests, int TotalTests)` alongside `PrepBriefPromptInput`; add static `PrepBriefCodingEvidence.Normalize(string? challengeKey, string? challengeTitle, string? language, string? status, int passedTests, int totalTests)` that applies all fallbacks/caps/clamping and is unit-tested with invalid values. Input gains final `IReadOnlyList<PrepBriefCodingEvidence> CodingAttempts`. Service loads up to 3 latest `coding_attempts` for profile key ordered `created_at DESC, id DESC` from columns and passes each through Normalize: title catalog cap 200 fallback key cap 80; language trim/lower cap 20, fallback `unknown` only when not `csharp`/`python`; status trim/lower cap 20, fallback `unknown` only when not `passed`/`failed`/`compile_error`/`runtime_error`/`timeout`; counts non-negative with passed<=total defensively. `ProgressSummary` (private, tested via `UserContent`) emits `Coding attempts: None.` or `Coding attempts:` immediately AFTER `Practice drills` and BEFORE `Career Profile`, each line `- {Safe(Truncate(title,200))} ({Safe(Truncate(language,20))}): {status} {passed}/{total}`; total 4000 cap; exactly five fences. Update existing `prep-brief-2` assertions to `prep-brief-3` in `PrepBriefPromptsTests`, `PrepBriefTests`, `PrepBriefPracticeTests`.
- Web: `CodeEditor` optional `language?: "csharp" | "python"` default `"csharp"` and `path?: string` default `answer.cs` csharp / `answer.py` python; set matching Monaco `language` and `defaultLanguage` props (default csharp / answer.cs; python / answer.py); existing code-answer-form C# default unchanged. `CodingLab` groups by `careerProfileDisplayName` and language labels C#/Python; each challenge draft initialized starter; unique path `coding/${key}.${cs|py}` and label `{title} code`; trimmed-length counter `{trimmedLength} / 20,000 characters`; trimmed-empty disables Run without showing the over-limit alert; trimmed length >20,000 disables Run and shows `role="alert"` "Write between 1 and 20,000 characters."; global one in-flight: all Run buttons disabled, active visible `Running.`, `aria-busy="true"`, accessible name `Running. {title}` while idle name `Run tests for {title}`, synchronous ref/state guard, after completion/failure guard clears and per-challenge disabled rules restore; POST body `{ challengeKey, code: code.trim() }` via `apiFetch`; result panel `role="status"` `aria-live="polite"` status copy exact spec R4, per-test text `Passed`/`Failed` + message, error text when present, status-aware previous copy exact spec R4; failure `role="alert"` via `userMessage(caught, "Couldn't run the tests. Try again.")` re-enable; works at 320px with existing Stagecraft components and never renders raw enum keys; drafts reset on reload. `/coding` page server component loads challenges via `serverApiJson`, unauthenticated redirect `/signin?returnUrl=%2Fcoding`, NotReadyError -> `ConnectingShell`, other errors rely on `(app)/error.tsx`. Nav add `Coding Lab` `/coding` with `Code2` icon + page title. Copy exact: section labels use `C#` and `Python`, status strings as spec.
- Docs/CI: update PRODUCT_SPEC, ROADMAP, API_SPEC (§ coding routes/status/errors §11/DELETE §9/Prep Brief prep-brief-3), AI_INTEGRATION, DATABASE_SCHEMA (1.8 group/data bullet/relationships/indexes), schema.sql, SECURITY_PRIVACY §1/3/5/7/8, DECISION_LOG D-072 + D-015/D-033/D-065 supersession note + technical qualification near line 84, GLOSSARY one `Coding Attempt`; in `.github/workflows/ci.yml` add `actions/setup-python` with Python 3.11+ (e.g. `python-version: '3.11'`) to the `dotnet` job before its Test step (before `dotnet test`).
- Test commands: `dotnet test`; from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Integration tests require Docker. No xUnit `--nologo`.

## Review Focus

1. **Runner preflight/classification and safety limits.** Task 1 tests for capability parsing, reference validation, candidate contract error compile_error vs 503, Python syntax, env scrub, output cap, timeout build/run, cleanup, cancellation.
2. **Attempt API validation/order/previousAttempt and deletion.** Task 2 tests.
3. **Prep Brief evidence order/fallbacks/truncation and version bump.** Task 3 tests.
4. **Coding Lab UI concurrency/result/accessibility and CodeEditor language/path defaults.** Task 4 tests.

---

### Task 1: Challenge catalog and execution runner

**Covers:** R1, R2

**Files:**
- Create: `src/InterviewCoach.Application/Coding/CodingContracts.cs`
- Create: `src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs`
- Create: `src/InterviewCoach.Infrastructure/Coding/CodingRunnerOptions.cs`
- Create: `src/InterviewCoach.Infrastructure/Coding/ProcessCodeExecutionRunner.cs`
- Create: `src/InterviewCoach.Infrastructure/Coding/CodingDiagnostics.cs` (tool output parsers, build/error classifiers, sanitizers, UTF-8 code-point cap helper)
- Modify: `src/InterviewCoach.Api/Program.cs` (register options validation + runner; endpoint mapping comes Task 2)
- Test: `tests/InterviewCoach.UnitTests/Coding/CodingChallengeCatalogTests.cs`, `CodingRunnerTests.cs` (and classifier/cap helpers tests)

**Interfaces:** exact Global Constraints records/catalog/options/runner; `CodeRunnerUnavailableException` in `InterviewCoach.Application.Coding`.

- [ ] **Step 1: Write failing unit tests:** catalog shape/four challenges/keys/roles/display names `.NET Backend Engineer`/`AI Engineer`/languages/4 test names/starter contains `class Solution` + exact signatures for both C# challenges/empty-array starter rules; separate `CodingChallengeHarness` fields (FileName/EntryPoint/4 TestNames/Source/ReferenceSolution non-empty); public views omit entryPoint/harness/testNames/reference; `CodingRunnerOptions` validation rejects TimeoutSeconds 0/121; capability parsers for dotnet SDK 10 vs runtime-only/8 and Python 3.11 vs 3.10, executable-not-working-tool, wrong-SDK/wrong-Python capability -> 503, reference validation success criterion (reference passes protocol/all expected tests) and failure -> 503, preflight cancellation propagates `OperationCanceledException`; cache behavior and bounded cache-miss validation (min 5s/remaining timeout, linked cancellation); diagnostic sanitizer/classifier candidate error, harness-referenced candidate contract error -> compile_error generic, SDK/MSBuild infra -> 503, Python candidate `SyntaxError`/`IndentationError` -> `compile_error`, harness Python syntax/import -> 503; caps: tests max 20, per-test message 300, error fields 2,000; output cap exact UTF-8 code-point boundary; real runner C# and Python pass/fail/compile_error (including Python syntax -> compile_error)/runtime_error/timeout-during-build/timeout-during-run/forged-stdout/missing-result/nonce-count-name-order mismatch/missing-executable/temp-cleanup/env-scrub sentinel/cancellation (no permanent skip; Python 3.11+ required).
- [ ] **Step 2: Run failing tests** (`dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~Coding"`).
- [ ] **Step 3: Implement** catalog, harness/reference sources per Global Constraints (hidden test assertions controlled messages), options validation, runner preflight/cache/execution/protocol/sanitization/cleanup, DI registration in `Program.cs`.
- [ ] **Step 4: Run** unit `Coding` tests and ensure build passes.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(coding): add challenge catalog and process runner"`.

---

### Task 2: Coding attempts persistence, API and deletion cleanup

**Covers:** R3

**Files:**
- Create: `src/InterviewCoach.Domain/Coding/CodingAttempt.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/CodingAttemptConfiguration.cs`
- Create: migration `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_CodingAttempts.cs` (generated with Designer + `AppDbContextModelSnapshot.cs`)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Create: `src/InterviewCoach.Application/Coding/CodingAttemptContracts.cs` (`CodingAttemptInput`, `CodingAttemptView`, `CodingAttemptPreviousView`, errors)
- Create: `src/InterviewCoach.Infrastructure/Coding/CodingAttemptService.cs`
- Create: `src/InterviewCoach.Api/Endpoints/CodingEndpoints.cs`; modify `Program.cs` map/register service
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs` (delete coding_attempts in transaction)
- Modify: `docs/database/schema.sql` (coding_attempts exact named checks/indexes)
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (insert `"coding_attempts"` alphabetically after `"career_profiles"`)
- Modify test cleanup bases as needed: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTestBase.cs`, `PrepBriefTests`/`PrepBriefPracticeTests`/`DeletionTestBase` add `DELETE FROM coding_attempts;`; new coding tests clear `coding_attempts` before each test
- Modify: `tests/InterviewCoach.IntegrationTests/Deletion/AllDataDeletionTests.cs` seed a coding attempt and assert zero after deletion
- Modify `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs` add `WithCodingRunner(ICodeExecutionRunner runner)` helper replacing DI runner
- Create: `tests/InterviewCoach.IntegrationTests/Coding/CodingAttemptTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/CodingAttemptPersistenceTests.cs`

**Interfaces:** exact Global Constraints API/view/isolation/checks/indexes; `CodingAttemptService` uses `AppDbContext`, `ICodeExecutionRunner`, `TimeProvider`.

- [ ] **Step 1: Write failing integration tests:** schema checks/round-trip/index integrity; GET challenges auth/bare array/public shape/no hidden fields while runner unavailable; POST validation order/errors (blank/unknown challenge, blank/over-20k trimmed code, missing/null fields, non-string/empty body framework 400)/auth/antiforgery/no consent; fake runner pass/fail/compile_error/runtime_error/timeout persisted exact fields/code trimmed/result JSON/status/counts and exact lowercase snake_case strings in stored result AND in POST/GET view `status` and `previousAttempt.status` (explicitly assert `compile_error`/`runtime_error`, never `compileError`/`runtimeError`); views omit code; previousAttempt self-exclusion and fixed-clock tie ordering; GET by guid/404/malformed 404; runner 503 returns ProblemDetails status 503 code `CODING_RUNNER_UNAVAILABLE` detail "The code runner is unavailable. Try again." and stores no row; cancellation via `CodingAttemptService.SubmitAsync` with canceled token/fake runner throwing `OperationCanceledException` propagates cancellation and leaves zero `coding_attempts` rows; DELETE /data leaves zero coding_attempts; no AI/ledger/Interview/Progress writes.
- [ ] **Step 2: Run failing tests:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CodingAttempt"`.
- [ ] **Step 3: Implement** entity/config/migration/DbSet/schema.sql, service/endpoints/DI, deletion cleanup, test cleanup updates, InitialMigrationTests/AllDataDeletionTests.
- [ ] **Step 4: Run:** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CodingAttempt|FullyQualifiedName~DeletionTests|FullyQualifiedName~AllDataDeletionTests|FullyQualifiedName~InitialMigrationTests"` + build.
- [ ] **Step 5: Commit:** `git add src tests docs/database/schema.sql && git commit -m "feat(coding): persist attempts and expose coding API"`.

---

### Task 3: Prep Brief coding-attempt evidence

**Covers:** R5

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefPrompts.cs`
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs`
- Test: `tests/InterviewCoach.UnitTests/PrepBriefs/PrepBriefPromptsTests.cs`, `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs`, update `PrepBriefPracticeTests.cs` prompt-version assertions

**Interfaces:** `PrepBriefCodingEvidence` record alongside `PrepBriefPromptInput`; input final `CodingAttempts`; `PromptVersion = "prep-brief-3"`; service query/format/fallbacks per Global Constraints; `ProgressSummary` remains private.

- [ ] **Step 1: Write failing unit tests:** version `prep-brief-3`; empty `Coding attempts: None.` after `Practice drills: None.`; ordering after drills before Career Profile; exact line format/caps/escaping; `PrepBriefCodingEvidence.Normalize` unit tests with invalid language/status values fallback `unknown`/`unknown` (accepted sets only `csharp|python`, `passed|failed|compile_error|runtime_error|timeout`), unknown key/title fallbacks and negative/passed>total counts clamp; truncation behavior with oversized drills (coding attempts truncated deterministically); still five fences. Update `Input()` helper with `[]`.
- [ ] **Step 2: Write failing integration test:** seed 4 valid constrained coding_attempts rows across profiles/keys with different created_at/id (do NOT insert constraint-violating rows into the shared DB); generate brief; assert last AI UserContent contains only newest 3 in created_at desc/id desc order with title/language/status/passed/total; hash invalidates nested GET until regenerate; by-id read unchanged; update existing prompt-version assertions to `prep-brief-3`.
- [ ] **Step 3: Implement** prompt/evidence/service query; update prompt-version assertions.
- [ ] **Step 4: Run:** `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~PrepBriefPromptsTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~PrepBriefTests|FullyQualifiedName~PrepBriefPracticeTests"`.
- [ ] **Step 5: Commit:** `git add src tests && git commit -m "feat(prep-briefs): include coding attempt evidence"`.

---

### Task 4: Coding Lab UI, Monaco language support and navigation

**Covers:** R4

**Files:**
- Create: `web/src/lib/coding/types.ts`
- Create: `web/src/components/coding/coding-lab.tsx`
- Create: `web/src/app/(app)/coding/page.tsx`
- Test: `web/src/components/coding/coding-lab.test.tsx`, `web/src/app/(app)/coding/coding-page.test.tsx`
- Modify: `web/src/components/interviews/code-editor.tsx` (optional language/path)
- Modify: `web/src/components/app-shell/nav.ts` + app-shell tests (`app-shell.test.tsx`, drawer/rail tests as affected)
- Test: extend `web/src/components/interviews/code-answer-form.test.tsx` if needed for default C# path.

**Interfaces:** `CodingChallenge` client type `{ key,title,language,careerProfileKey,careerProfileDisplayName,description,starterCode }`; `CodingAttemptView` shapes matching R3; `CodeEditor` language/path optional defaults; page/client behavior/copy exact Global Constraints/R4.

- [ ] **Step 1: Write failing web tests:** Coding Lab renders grouped profile display names/language labels/title/description/starter; unique Monaco paths/languages (matching `language` + `defaultLanguage` props); draft independence; trimmed counter; trimmed-empty disables Run with no over-limit alert, >20,000 disables Run and shows `"Write between 1 and 20,000 characters."` alert; global one-active-run all buttons disabled/busy accessible name `Running. {title}`/visible Running./synchronous duplicate guard/per-challenge guard restored (other challenge with empty draft stays disabled); result statuses/tests Passed/Failed labels/messages/errors/previous status copy/live region; coded 503 alert/re-enable; edit/re-run; no raw enum keys and 320px/Stagecraft classes; nav/page title/shell tests updated; CodeEditor C# default `answer.cs`/`csharp` remains including existing `code-answer-form.tsx` test, python default `answer.py`/`python`; page redirect/NotReady/error-boundary from server page tests.
- [ ] **Step 2: Run failing tests** target files.
- [ ] **Step 3: Implement** types/client/page/CodeEditor/nav; update shell tests.
- [ ] **Step 4: Run** targeted vitest, `npx tsc --noEmit`, `npm run lint`.
- [ ] **Step 5: Commit:** `git add web/src && git commit -m "feat(web): add coding lab with C# and Python editors"`.

---

### Task 5: Documentation, CI Python setup and full gates

**Covers:** R6

**Files:** `docs/PRODUCT_SPEC.md`, `docs/ROADMAP.md`, `docs/API_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql` (verify parity), `docs/SECURITY_PRIVACY.md`, `docs/DECISION_LOG.md`, `GLOSSARY.md`, `.github/workflows/ci.yml`.

- [ ] **Step 1: Update docs/CI** per Global Constraints/R6; verify single glossary entries, no stale `prep-brief-2` current-version refs in API/AI docs, schema.sql matches migration, CI setup-python 3.11+.
- [ ] **Step 2: Run full gates:** `dotnet test`; from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- [ ] **Step 3: Commit:** `git add docs GLOSSARY.md .github/workflows/ci.yml && git commit -m "docs(coding): document verified coding lab and evidence"`.
