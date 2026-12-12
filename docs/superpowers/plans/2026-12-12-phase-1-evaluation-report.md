# Phase 1 · Piece 5 — Evaluation, Directives and Report Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Hidden per-Turn evaluation, one-turn-lag Directives, the rubric-scored report on every ended path, report retry, and the ended-room report view.

**Architecture:** Two tables (`answer_evaluations`, `interview_reports`) and a `judged_level`. `AnswerEvaluationService` runs in a child DI scope in parallel with next-question generation, validates against the interview's rubric version and upserts by `turn_id`. `ReportService` claims the report with a pending insert, catches every AI error into `failed`, and computes the weighted overall from assessed dimensions. The turn prompt moves to `interview-turn-2` with the N−2 directive. Budget spend/guard include eval/report prefixes.

**Tech Stack:** .NET 10, EF Core 10, xUnit v3 + Testcontainers, Next.js 16, Vitest/RTL.

**Spec:** `docs/superpowers/specs/2026-12-12-phase-1-evaluation-report-design.md`

**Branch:** phase-1-evaluation-report (from main) — final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(phase-1-evaluation-report): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- **Eval shape:** dimensions `[{ key, displayName, score: 1-10|null, assessed, evidence }]`, strengths, weaknesses, improvedAnswer; directive `{ type: topic|difficulty|none, competencyKey?, note? }` in the `directive` column only. `displayName` from the rubric.
- **Report shape:** `{ overall, assessedLevel, dimensions: [{ key, displayName, score|null, assessed, weight, evidence }], strengths, weaknesses, improvedAnswers: [{ turnId, example }], recommendedPractice, coverage: { coveredCompetencies, missedCompetencies } }`.
- **Prompt versions:** turn `interview-turn-2`; eval `answer-eval-1`; report `report-1`.
- **Operation ids:** `interview:<id>:eval:<turnId>:gen:<hex8>`, `interview:<id>:report:<version>:gen:<hex8>`; ledger prefixes `turn:`, `eval:`, `report:`.
- **Directive lag:** Turn N uses the newest eval with Turn sequence ≤ N−2. `note` is never rendered.
- **Eval rules:** non-numeric/missing/blank evidence → null+unassessed; numeric with evidence clamps 1–10; unknown/duplicate keys dropped; zero usable dimensions → no row + 502 on retry. Judged level = `startingLevel`.
- **Report rules:** omitted rubric dimension → null+unassessed; snapshot weights replace model weights; overall = renormalised weighted average of assessed dimensions, 1 decimal; coverage derived from plan+answered Turns; `coverage_partial` for missed competency or unassessed dimension; no assessed dimension → failed. Completed reports are generation-time snapshots.
- **Errors:** `TURN_NOT_FOUND` 404 "Turn not found."; `TURN_NOT_ANSWERED` 409 "Answer the turn first."; `REPORT_NOT_FOUND` 404 "Report not found."; `REPORT_NOT_FAILED` 409 "This report can't be retried yet.".
- **Pending retry:** allowed after `created_at` > 2 minutes; stale row marked failed; new version; late writes discard unless still pending and latest.
- **Budget:** `AiBudget:InputTokensPerMinute=1800`, `OutputTokensPerMinute=500`; protected when reservation `reserved` OR latest report `pending`/`failed`; spend query includes all three prefixes; reconcile after report.
- **Privacy:** no scores/evidence/directives in any open-status response; fixed AI messages only; untrusted transcript/document data.
- **Test commands:** `dotnet test .`; web from `web/`: `npx vitest run`, `npx tsc --noEmit`, `npx eslint .`.

---

### Task 1: Schema — evaluations and reports

**Covers:** R1

**Files:**
- Create: `src/InterviewCoach.Domain/Interviews/{AnswerEvaluation.cs, InterviewReport.cs, ReportStatuses.cs}`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/{AnswerEvaluationConfiguration.cs, InterviewReportConfiguration.cs}`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_EvaluationsReports.cs` (generated)
- Modify: `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md`
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/EvaluationReportMigrationTests.cs`, `tests/.../Persistence/InitialMigrationTests.cs`

**Interfaces:**
- `AnswerEvaluation { Guid Id; Guid InterviewId; Guid TurnId; string JudgedLevel; string RubricVersion; string Scores = "{}"; string? Directive; string ModelId; string PromptVersion; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; }`
- `InterviewReport { Guid Id; Guid InterviewId; int Version; string Status = "pending"; string? Report; bool CoveragePartial; string? AssessedLevel; string ModelId; string PromptVersion; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; }`
- `ReportStatuses.{Pending, Completed, Failed}`.
- `AppDbContext.AnswerEvaluations`, `InterviewReports`.
- Unique `(turn_id)`, `(interview_id, version)`; cascade FKs; checks on `status IN ('pending','completed','failed')`.

- [ ] **Step 1: Write the failing migration test** (information_schema/pg_indexes, rolled-back transaction): tables/columns, both unique indexes, status check, `judged_level`/`rubric_version`, then update `InitialMigrationTests` expected list.
- [ ] **Step 2: Run** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~EvaluationReportMigrationTests|FullyQualifiedName~InitialMigrationTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** entities/configs/migration (`dotnet ef migrations add EvaluationsReports -o Persistence/Migrations -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api`) and docs schema. In `DATABASE_SCHEMA.md`, replace "Preserve old evaluation versions; re-evaluation creates a new record" (line 16) and the `answer_id, created_at DESC` index note (lines 69–70) with the upsert-by-`turn_id` and `interview_reports` model.
- [ ] **Step 4: Run** Step 2, then `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Migration"`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(evaluation): schema for evaluations and reports (R1)`

---

### Task 2: Evaluation core — prompt, validation, upsert

**Covers:** R2, R4 (service), R9 (spend prefixes), R12 (eval prompt fencing/no logging)

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/EvaluationContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/{AnswerEvaluationService.cs, EvaluationPrompts.cs, Evaluation.schema.json, EvaluationValidation.cs}`
- Modify: `src/InterviewCoach.Infrastructure/Ai/InterviewBudget.cs` (prefixes/guard), `src/InterviewCoach.Infrastructure/DependencyInjection.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/{EvaluationValidationTests.cs, EvaluationPromptsTests.cs}`, `tests/InterviewCoach.IntegrationTests/Interviews/{EvaluationTests.cs, InterviewBudgetTests.cs}`

**Interfaces:**
- `AnswerEvaluationService(IServiceScopeFactory scopes)` with `Task<DocumentOutcome<TurnEvaluationResponse>> EvaluateAsync(Guid interviewId, Guid turnId, CancellationToken ct)`, `Task<EvaluationView?> GetAsync(Guid turnId, CancellationToken ct)`.
- `TurnEvaluationResponse(string Status, EvaluationView? Evaluation)` — `Status` is `recorded`; `Evaluation` is null while the Interview is open and the view when `ended`. Outcomes: `INTERVIEW_NOT_FOUND` 404, `TURN_NOT_FOUND` 404, `TURN_NOT_ANSWERED` 409, `AI_OUTPUT_INVALID` 502 (zero usable dimensions, no upsert), or success. `EvaluationView` does not carry `sequence`/`question`.
- `EvaluationModel`/normalised `EvaluationView`:
  `(Guid TurnId, string JudgedLevel, string CompetencyKey, IReadOnlyList<EvaluationDimension> Dimensions, string[] Strengths, string[] Weaknesses, string ImprovedAnswer, EvaluationDirective Directive)`, dimension `(Key, DisplayName, int? Score, bool Assessed, string Evidence)`.
- `TurnEvaluationResponse` is declared once in Task 2's `EvaluationContracts.cs`; Task 4 only consumes it (do not redeclare in `InterviewContracts.cs`). The active response serializes with `JsonIgnore(WhenWritingNull)` on `Evaluation` so it is `{ status: "recorded" }`, not `"evaluation": null`.
- `EvaluationValidation.Normalize(EvaluationModel model, RubricSnapshot rubric, Guid turnId, string competencyKey, string judgedLevel)` returns `EvaluationView?` (null when zero usable dimensions); `competencyKey` comes from the `interview_turns` row and a test pins that a topic directive never changes it.
- `AnswerEvaluationService.LatestDirectiveAsync(Guid interviewId, int maxSequence, CancellationToken ct)` returns the newest `EvaluationDirective?` with `Sequence ≤ maxSequence`.
- `RubricSnapshot` lives in `src/InterviewCoach.Infrastructure/Interviews/RubricSnapshot.cs` (Infrastructure, because it loads EF): reuse `Infrastructure.CareerProfiles.RubricDimension` via `using` alias; `RubricSnapshot.LoadAsync(AppDbContext db, Guid careerProfileVersionId, ct)` parses `CareerProfileVersion.RubricDefinition` **by the interview's version id** (a new loader; do not reuse `InterviewProfileSnapshot.LoadAsync`, which resolves the current published version).
- The eval schema accepts `score: number|null` and optional/blank `evidence` by design (no `minimum`/`required` on them), so the server clamp/null rules are reachable; an omitted directive normalises to `{ type: "none" }`.
- `InterviewBudget.IsProtectedAsync` now protects `reserved` OR latest report pending/failed; `TurnSpendAsync` prefix query accepts `turn:`, `eval:`, `report:`.
- `AiBudgetOptions` defaults 1800/500.

- [ ] **Step 1: Write failing unit tests:** normalize null/blank evidence, clamp 0/11, drop unknown/duplicate keys, displayName overwrite, zero-dimension null, directive unknown type/key, and the eval prompt fences answer text (a marker/instruction inside it cannot escape the delimiters) while no answer text reaches logs.
- [ ] **Step 2: Write failing service tests** (no HTTP route yet): `AnswerEvaluationService.EvaluateAsync` upserts one row by turn_id; judged level startingLevel; `GetAsync` returns null for an unanswered Turn; retry replaces; eval ledger row prefix. In `InterviewBudgetTests`, replace `Protected_only_when_ready_or_active_with_a_reserved_row` with `protected_when_reserved_even_paused`, `protected_when_latest_report_failed`, and `not_protected_when_reconciled_without_report` (negative case), and assert the spend query sums `turn:`/`eval:`/`report:` prefixes.
- [ ] **Step 3: Run** unit + `--filter "FullyQualifiedName~EvaluationTests"`. Expected: FAIL.
- [ ] **Step 4: Implement** prompt/schema/normalizer/service; eval call in its own child scope (scope per call); rubric loaded by `career_profile_version_id`. Zero usable dimensions returns `DocumentOutcome.Failed(502, "AI_OUTPUT_INVALID", …)` and no upsert; the answer path swallows that failure (R3), the retry route surfaces it (R4).
- [ ] **Step 5: Run** the filters, then `dotnet test .`. Expected: PASS.
- [ ] **Step 6: Commit:** `feat(evaluation): per-turn evaluation with normalization and retry (R2, R4)`

---

### Task 3: Turn-loop integration and directives

**Covers:** R3 (loop/directive), R9 (parallel scope)

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/{InterviewTurnService.cs, InterviewPrompts.cs}` (the effective difficulty band is passed through `TurnPromptInput`; no `TurnValidation` change)
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/FakeAiProvider.cs` (dispatch by `OperationId` prefix and per-operation failure)
- Modify: `src/InterviewCoach.Application/Interviews/InterviewPlanner.cs` (PromptVersion `interview-turn-2`; `NextCompetency(InterviewPlan plan, IReadOnlyList<PlanTurnEvidence> turns, EvaluationDirective? directive)` — callers: `InterviewTurnService`, `InterviewPlannerTests` (5), `InterviewTurnTests`)
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTurnTests.cs` (update the hard-limit `CallCount` expectation for the eval call)
- Test: `tests/InterviewCoach.UnitTests/Interviews/{InterviewPromptsTests.cs, InterviewPlannerTests.cs}`

**Interfaces:**
- `InterviewTurnService` consumes `AnswerEvaluationService` and `IServiceScopeFactory`.
- `TurnPromptInput` gains `EvaluationDirective? PreviousDirective`.
- `InterviewPlanner.NextCompetency` first honours an in-plan topic directive with `TargetTurns - primaryAnsweredTurns > 0`.
- Difficulty directive shifts `Difficulty.MinLevel`/`MaxLevel` one step, clamped; `ai_assessed` unchanged.

- [ ] **Step 1: Write failing tests:** directive from Turn 1 reaches Turn 3 and not Turn 2 (`directive_reaches_turn_three_only`); note absent from prompt; topic override persisted key; a directive for an out-of-plan competency or one with zero remaining `targetTurns` does not change the plan's choice; difficulty band shift; prompt version `interview-turn-2`; `evaluation_uses_its_own_scope` (two provider calls, no context concurrency error); the hard-limit answer's evaluation row exists before the Interview ends and the resulting report's evaluations contain the final Turn.
- [ ] **Step 2: Run** the filters. Expected: FAIL.
- [ ] **Step 3: Implement.** Change `AnswerAsync` so the answer commit **does not** stamp `ended`/reconcile in the same transaction: (a) commit the answer while the Interview is still `active`; (b) the **shared generation path** (used by both new answers and replay/Continue) loads the directive from the newest evaluation with `Sequence ≤ answered.Sequence − 1` before building the prompt; (c) start `AnswerEvaluationService.EvaluateAsync` (child scope) and (d) generate the next question with the directive applied; (e) await the evaluation; (f) only then, on the hard limit, claim `ended` with the conditional update and reconcile (no next question); the eval row is committed before that claim. Replay/Continue never starts an evaluation (an existing or missing row both skip; R3 has no automatic retry).
- [ ] **Step 4: Run** filters, then `dotnet test .`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(evaluation): parallel evaluation and one-turn directives (R3)`

---

### Task 4: Report service, ended paths and API

**Covers:** R5, R6, R7, R8, R9 (reconcile), R11 (API part), R12 (report prompt fencing)

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/ReportContracts.cs`
- Create: `src/InterviewCoach.Infrastructure/Interviews/{ReportService.cs, ReportPrompts.cs, Report.schema.json, ReportValidation.cs}`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/{InterviewService.cs, InterviewTurnService.cs}`
- Modify: `src/InterviewCoach.Application/Interviews/InterviewContracts.cs` (`InterviewErrors`) — `TurnEvaluationResponse` stays in Task 2's `EvaluationContracts.cs`.
- Modify: `src/InterviewCoach.Infrastructure/DependencyInjection.cs` (register `ReportService`)
- Modify: `src/InterviewCoach.Api/Endpoints/InterviewEndpoints.cs`, `docs/API_SPEC.md`
- Modify: `tests/InterviewCoach.IntegrationTests/Interviews/{InterviewTurnTests.cs, InterviewLifecycleTests.cs}` (counts and idempotent complete)
- Test: `tests/InterviewCoach.UnitTests/Interviews/ReportValidationTests.cs`, `tests/InterviewCoach.IntegrationTests/Interviews/ReportTests.cs`

**Interfaces:**
- `ReportService.GenerateAsync(Interview interview, CancellationToken ct)` → `InterviewReport`; `Task<ReportView?> GetAsync(Guid interviewId, ct)`.
- `ReportView(Guid Id, Guid InterviewId, int Version, string Status, string? AssessedLevel, bool CoveragePartial, JsonElement? Report, IReadOnlyList<ReportEvaluationView> Evaluations, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)`.
- `ReportEvaluationView(Guid TurnId, int Sequence, string Question, string JudgedLevel, string CompetencyKey, IReadOnlyList<EvaluationDimension> Dimensions, string[] Strengths, string[] Weaknesses, string ImprovedAnswer, EvaluationDirective Directive)` — distinct from `EvaluationView` so R4's ended response does not gain `sequence`/`question`.
- `CompleteInterviewResponse(InterviewDetail Interview, TurnView? LatestTurn, bool Ended, string? ReportStatus)`.
- Report prompt version `report-1`; operation id `interview:<id>:report:<version>:gen:<hex8>`.
- Endpoints: `POST /interviews/{id}/turns/{turnId}/evaluate`, `POST /interviews/{id}/report/retry`, `GET /interviews/{id}/report`.

- [ ] **Step 1: Write failing unit tests:** report dimension rules, weight overwrite/renormalise/1-decimal overall, omitted dimension, coverage derivation, assessed-level fallback, improvedAnswers from evaluations, no-assessed → failed.
- [ ] **Step 2: Write failing integration tests:** complete/hard-limit answer/hard-limit heartbeat each produce one report (`concurrent_ended_paths_one_report`); every AiException stores failed + 200 (`report_failure_returns_failed_200`); single-winner claim; `rubric_snapshot_survives_new_publication`; route tests `TURN_NOT_FOUND`, `TURN_NOT_ANSWERED`, 502 with no upsert, active `{ status: "recorded" }` vs ended payload, and budget-guard protection; learning-mode eval stored; consent 403 on evaluate; `ai_assessed` end-to-end; eval failure still returns answer/next question and leaves no eval; no eval for opening Turn; no eval fields in transcript; retry version 1 when ended with no row; retry new version; stale pending; pending age by `createdAt`; late stale-pending write discarded; failed no-answer not retryable; failed report retries at the cap; a report generates after Ended with a reserved/reconciled row; concurrent retry unique-conflict returns the winner; complete loser returns latest `reportStatus`; 409 copy; report 404 while open; hidden/open; ledger actual cost; `CompleteInterviewResponse`; 401/antiforgery.
- [ ] **Step 3: Run** filters. Expected: FAIL.
- [ ] **Step 4: Implement.** Sequence for every ended path: (a) conditional `UPDATE … status IN (open/expired)`; (b) only the winner inserts `pending` (unique `(interview_id, version)` as second claim; a unique conflict reloads and returns the winner's report); (c) no answered Turns → `failed` row with no model call; (d) `ReportService` calls the model and catches every `AiException` into a `failed` row; (e) a late completion updates its row only while it is still `pending` and the latest version, otherwise discards; (f) successful validation writes `completed`; (g) reconcile after the row write; (h) complete maps the result into `CompleteInterviewResponse`, and a loser reads `reportStatus` from the latest report (null when no row). The report read and retry routes run the lazy sweep first. Retry: stale/failed → mark failed, insert `max+1`, same call path; a no-row ended Interview creates version 1.
- [ ] **Step 5: Run** filters, then `dotnet test .`. Expected: PASS.
- [ ] **Step 6: Commit:** `feat(evaluation): reports on every ended path with retry (R5-R8)`

---

### Task 5: Web ended-room report

**Covers:** R10

**Files:**
- Create: `web/src/components/interviews/report-view.tsx`
- Modify: `web/src/components/interviews/interview-room.tsx`, `web/src/lib/interviews/types.ts`
- Test: `web/src/components/interviews/report-view.test.tsx`, `interview-room.test.tsx`

**Interfaces:**
- Types: `ReportDimension`, `ReportEvaluation`, `InterviewReportView`, `CompleteInterviewResponse`.
- `ReportView({ interview, report, error, hasAnsweredTurn, onRetry })` where `report: InterviewReportView | null`, `error: string | null`, `hasAnsweredTurn: boolean`, `onRetry: () => void`; it owns the pending poll and retry visibility.
- `interview-room.tsx` types the `complete` response as `CompleteInterviewResponse` and passes the latest report status into the ended state; the room fetches `/report` after Ended.

- [ ] **Step 1: Write failing tests:** full report, unassessed dimension, partial note, failed retry, pending poll then retry, pending `createdAt` over 2 minutes shows Retry before the server changes it, no report, hidden while active, assessed level only for ai_assessed, per-question evaluations rendered.
- [ ] **Step 2: Run** `npx vitest run src/components/interviews`. Expected: FAIL.
- [ ] **Step 3: Implement** the R10 render list: overall, assessed level (AI-assessed only), partial-coverage note, dimension table (score or "Not assessed", weight), strengths, weaknesses, improved answers, recommended practice, per-question evaluations; plus failed/pending/no-row states and Retry rules.
- [ ] **Step 4: Run** Step 2, `npx vitest run`, `npx tsc --noEmit`, `npx eslint .`. Expected: PASS.
- [ ] **Step 5: Commit:** `feat(web): ended interview report with retry (R10)`

---

### Task 6: Docs and full gates

**Covers:** R11

**Files:**
- Modify: `docs/API_SPEC.md`, `docs/AI_INTEGRATION.md`, `docs/TECHNICAL_ARCHITECTURE.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `GLOSSARY.md`

- [ ] **Step 1:** API_SPEC §1 (retried complete 200), §7/§8/§11: Turn-id evaluate (restricted active), report routes/fields/errors, complete `reportStatus`, retried complete 200, remove `next-turn-directive`, "Read report and evaluation versions", `session_reports`, stale evaluation wording and "ends with no AI call" (replace with "evaluates then ends").
- [ ] **Step 2:** AI_INTEGRATION §3/§4/§7 (inline parallel child scope, one-turn lag, upsert, no pending row); TECHNICAL_ARCHITECTURE directive/pending lines; DATABASE_SCHEMA/schema.sql `interview_reports`, no immutable-evaluation wording. Add an eval/report prompt test asserting untrusted answers are fenced and a directive `note` is never rendered.
- [ ] **Step 3:** GLOSSARY Evaluation/Report/Directive.
- [ ] **Step 4: Run** `dotnet test .`, web `npx vitest run`, `npx tsc --noEmit`, `npx eslint .`. Expected: PASS.
- [ ] **Step 5: Commit:** `docs(evaluation): API, AI integration and schema reconciled (R11)`

---

## Review Focus

1. **Provider/EF concurrency.** Evaluation runs in a child DI scope; a shared `AppDbContext` would fail under `Task.WhenAll`. Task 3 `evaluation_uses_its_own_scope`.
2. **Report at the cap.** Protection is reservation OR latest report pending/failed, and the report path stores failed on every AI error. Task 2 guard test + Task 4 `report_failure_returns_failed_200`.
3. **Directive lag.** Turn N uses ≤ N−2; a topic directive overrides only an in-plan competency with remaining turns. Task 3 `directive_reaches_turn_three_only`.
4. **Single-winner report.** Conditional ended claim + unique pending insert; concurrent paths produce one call/version. Task 4 `concurrent_ended_paths_one_report`.
5. **Snapshot rubric.** Scores/report read the rubric by `career_profile_version_id`, not the latest published version. Task 4 `rubric_snapshot_survives_new_publication`.

