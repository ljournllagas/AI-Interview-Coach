# Report-Item Grounded Explainer Implementation Plan

**Status:** reviewed

**Spec:** `docs/superpowers/specs/2026-12-23-report-item-explainer-design.md`

> To execute or resume this plan, invoke /planning.

**Goal:** Let the learner click `Explain this` on a completed report's dimension evidence, priority improvements, per-question improvements and stronger answers, and get a grounded, cited explanation of that one item.

**Architecture:** A new `ReportService.ReadSnapshotAsync` reads the latest completed report and its evaluation views without the sweep or comparables. `ExplainerService.ExplainReportItemAsync` resolves one item from that snapshot, sends only its label, text and (for turn items) question through the existing explainer prompt path (`explainer-2`), and returns the existing `ExplainerView`. The web adds `requestReportItemExplainer`, a collapsed `ReportItemExplainer` toggle wrapping `GroundedExplainer`, and places it in `report-view.tsx`. The AI consent version moves to `2026-12-23-report-explainer`.

## Global Constraints

- No migration, table or persistence change; the request writes only the provider's `ai_usage_ledger` row (R7).
- The request never runs `InterviewSweep` (R3, R7).
- Error copy, exact: `"Choose an explanation type."` on `mode`; `"Choose a report item."` on `itemKind`, `dimensionKey`, `turnId` or `itemIndex`; web `"This report item is no longer available for an explanation."` (R3, R11).
- Codes: `404 INTERVIEW_NOT_FOUND`, `404 REPORT_NOT_FOUND`, `403 CONSENT_REQUIRED`, `502 AI_OUTPUT_INVALID` (existing constants `InterviewErrors.NotFound`, `InterviewErrors.ReportNotFound`, `InterviewErrors.ConsentRequired`, `StudyErrors.AiOutputInvalid`).
- Prompt fields for `report`: `Report item: {Title}` (cap `MaxTitleCharacters` 500), `Question: {Question}` only when non-null (cap `MaxQuestionCharacters` 2000), `Text: {Body}` (cap `MaxBodyCharacters` 4000), inside the existing 6000-character budget loop (R4).
- Citations (R5): `report:dimension:{dimensionKey}` / `Report: {DisplayName} evidence`; `report:priority:{n}` / `Report: priority improvement {n}`; `report:turn:{seq}:improvement:{n}` / `Report: question {seq}, improvement {n}`; `report:turn:{seq}:stronger` / `Report: question {seq}, stronger answer`. `n` is `itemIndex + 1`; `seq` is `ReportEvaluationView.Sequence`. Title is the label without `Report: `.
- Consent version `2026-12-23-report-explainer`; voice consent stays `2026-12-19-user-keys` (R12).
- Toggle: visible `Explain this` plus sr-only ` ({sourceLabel})`, `aria-expanded`, `aria-controls={open ? panelId : undefined}`, wrapper `print:hidden`, `<Button type="button" variant="outline" size="sm" className="min-h-11 w-fit">` (R9).
- Do not edit `docs/DECISION_LOG.md`, `GLOSSARY.md`, `docs/ROADMAP.md` or the handoff (R14).
- One task per commit, tests in the same commit, subject `task N: <summary>`.

## Choices

- `ExplainerPrompts.ReportOperationId(Guid interviewId, string mode)` returns `$"explainer:report:{interviewId:D}:{mode}:gen:{Guid.NewGuid().ToString("N")[..8]}"`, next to the other operation-id helpers. Reason: same pattern as the existing three.
- `ReadSnapshotAsync` normalizes the deserialized document with `document with { Dimensions = document.Dimensions ?? [], Weaknesses = document.Weaknesses ?? [] }`; validation treats a null `Evidence` or a null weakness entry as blank via `string.IsNullOrWhiteSpace`. Reason: R3 step 2 says null lists count as empty; one place does it.
- The report case of `ExplainerPrompts.Fields` builds its list conditionally: `Report item`, then `Question` only when `input.Question is not null`, then `Text`. It reads `Title`, `Question` and `Body` from `ExplainerPromptInput`; every other field is null. Reason: reuse the existing record and loop.
- Server "non-blank" uses `string.IsNullOrWhiteSpace`; the client hides toggles with the stricter `hasSubstance`. Reason: the spec names each check; a whitespace-plus-punctuation item gets no toggle but would still validate.
- Validation error-key rules per kind (R3 step 3): a missing required field fails on that field; for `turn_improvement`, a null or unmatched `turnId` fails only `turnId` (no `itemIndex` check); each non-null unused field fails on its own name. All errors from `mode`, `itemKind` and the item fields are collected into one `Invalid`.
- Backend integration tests stay in `ExplainerTests.cs` (spec R13) with a new private seeding helper `SeedReportAsync`; seeding copies the entity shapes from `InterviewTestBase.SeedInterviewAsync` and `ReportTests.InsertReportAsync` / `InsertEvaluationAsync` / `SeedTurnAsync`, inserted through `factory.CreateDbContextForUser(userId)` inside `ApiFactory.UserScope(userId)`. Reason: the file already holds the explainer auth, consent, ledger and log helpers.
- Consent bump is its own task after the backend tasks, so each earlier task stays green with the old constant. Reason: one string in ~40 files is easier to review alone.
- In `report-view.tsx`, the toggle for a dimension goes after `RubricBandExplainer` (spec R10), wrapped so it renders even when `RubricBandExplainer` does not.

## Review Focus

1. A seeded marker in any excluded field (answer, hint, plan, directive, rubric, strengths, recommended practice, coverage, recommendations, assessed level, other dimension, other turn, other weakness) must be absent from the prompt (Task 2 `Report_prompt_contains_only_the_selected_item`).
2. A request for a stale open interview's user must not change that interview's status (Task 2 `Report_request_does_not_run_the_sweep`).
3. Another user's interview, a pending/failed report or a malformed stored report must give 404 with no AI call (Task 2 `Report_resolution_404s_precede_validation`).
4. Every invalid field case gives 400 on exactly the R3 field set, with no AI call (Task 2 `Report_validation_collects_field_errors`).
5. No request on report load, toggle open or collapse (Task 5 and Task 6 tests).

### Task 1: Report source, prompt version and report fields

**Covers:** R1, R4, R5 (label/source-id shape), R6
**Risk:** high — prompt change (`explainer-2`) and the report prompt boundary.

**Files:**
- Modify: `src/InterviewCoach.Application/Explainer/ExplainerContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Explainer/ExplainerPrompts.cs`
- Test: `tests/InterviewCoach.UnitTests/Explainer/ExplainerPromptsTests.cs`
- Test: `tests/InterviewCoach.UnitTests/Explainer/ExplainerRulesTests.cs`

**Interfaces:**
- Produces: `ExplainerSources.Report = "report"` (in `All`, after `PrepBank`); `public static class ReportExplainerItemKinds { ReportDimension = "report_dimension"; PriorityImprovement = "priority_improvement"; TurnImprovement = "turn_improvement"; StrongerAnswer = "stronger_answer"; public static readonly string[] All }`; `public sealed record ReportExplainerRequestInput(string? Mode, string? ItemKind, string? DimensionKey, Guid? TurnId, int? ItemIndex);` all in `ExplainerContracts.cs`. `ExplainerPrompts.ReportOperationId(Guid interviewId, string mode)`.

- [ ] **Step 1: Write the failing tests.**

```
ExplainerRulesTests line 15: Assert.Equal(["lesson", "reference", "prep_bank", "report"], ExplainerSources.All)
ReportExplainerItemKinds.All == ["report_dimension", "priority_improvement", "turn_improvement", "stronger_answer"]

ExplainerPromptsTests line 39: Assert.Equal("explainer-2", ExplainerPrompts.PromptVersion)
SystemInstruction starts "You explain one selected piece of study content or interview report feedback for a learner. "
SystemInstruction contains "For interview report feedback, explain the supplied feedback only; do not score the answer again, do not judge the learner, and do not add new feedback. "
  and that sentence appears before "Use only the supplied allowed citation source ids in citations."
(update every existing assertion that pins the old first sentence)

Report_fields_with_question:
  input = new ExplainerPromptInput("report", "simpler", "question 3, improvement 2", null, null, null, "Name the trade-off.", "How do you cache?", null, null, [citation("report", "report:turn:3:improvement:2", "Report: question 3, improvement 2")])
  content contains "Source type: report."
  data block lines, in order: "Report item: question 3, improvement 2", "Question: How do you cache?", "Text: Name the trade-off."
Report_fields_without_question:
  Question null -> lines "Report item: …", "Text: …"; no line starts "Question:"
Report_fields_escape_markers:
  Title, Question and Body each contain "----- BEGIN UNTRUSTED DATA -----" -> each line holds "[data marker removed]"
Report_text_is_clipped_by_the_budget:
  Question 2000 chars, Body 4000 chars -> the Text line is shorter than 4006 chars and the data block stays within 6000 chars
ReportOperationId matches ^explainer:report:{id:D}:why:gen:[0-9a-f]{8}$
```

- [ ] **Step 2: See it fail.** `dotnet test tests/InterviewCoach.UnitTests -v:q --filter "FullyQualifiedName~Explainer"`. Expected: FAIL (build error: `ExplainerSources.Report` does not exist).
- [ ] **Step 3: Implement.** Add the contracts. In `ExplainerPrompts`: `PromptVersion = "explainer-2"`; change the first `SystemInstruction` sentence and insert the report sentence before `"Use only the supplied allowed citation source ids in citations. "`; add `ReportOperationId`; add the `ExplainerSources.Report` case to `Fields` per Choices. Lesson, reference and Prep Bank fields stay unchanged.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS. Commit `task 1: add report explainer source and prompt fields`.

### Task 2: Report snapshot, service and endpoint

**Covers:** R2, R3, R4, R5, R7, R13 (backend)
**Risk:** high — new external endpoint that reads the learner's report and sends report text to the AI provider.

**Files:**
- Modify: `src/InterviewCoach.Application/Interviews/ReportContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/ReportService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Explainer/ExplainerService.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/ExplainerEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Explainer/ExplainerTests.cs`

**Interfaces:**
- Consumes: Task 1 contracts and `ExplainerPrompts.ReportOperationId`.
- Produces: `public sealed record ReportSnapshot(ReportDocument Document, IReadOnlyList<ReportEvaluationView> Evaluations);` in `ReportContracts.cs`; `public async Task<DocumentOutcome<ReportSnapshot>> ReadSnapshotAsync(Guid interviewId, CancellationToken ct)` on `ReportService`; `public async Task<DocumentOutcome<ExplainerView>> ExplainReportItemAsync(Guid interviewId, ReportExplainerRequestInput? input, CancellationToken ct)` on `ExplainerService` (constructor gains `ReportService reports` as the last parameter); route `POST /api/v1/explainer/interviews/{interviewId:guid}/report-items`.

- [ ] **Step 1: Write the failing tests.** Add a helper `ReportItemPath(Guid interviewId) => $"{BasePath}/interviews/{interviewId:D}/report-items"` and `SeedReportAsync(Guid userId, …)` returning `(Guid InterviewId, Guid Turn1Id, Guid Turn2Id)`. The default seed: an `ended` interview (profile key `dotnet-backend-engineer`) with `Plan` holding marker `PLANMARK`; turn 1 (sequence 1) question `"Q1 How do you cache?"`, answer `ANSWERMARK`; turn 2 (sequence 2) question `OTHERQUESTIONMARK`; one `InterviewTurnHints` row on turn 1 with text `HINTMARK`; evaluations for both turns with `Weaknesses` turn 1 `["Name the trade-off.", "Mention TTL.", " "]`, turn 2 `["OTHERTURNWEAKMARK"]`, turn 1 `ImprovedAnswer` `"Use a cache-aside pattern."`, turn 2 `ImprovedAnswer` `""`, `Strengths` `["STRENGTHMARK"]`, `Directive` containing `DIRECTIVEMARK`; a `completed` report (version 1) whose `ReportDocument` (serialized with `new JsonSerializerOptions(JsonSerializerDefaults.Web)`) has dimensions `dotnet.caching` (display `"Caching"`, assessed, evidence `"Explained cache-aside."`), `communication` (display `"Communication"`, assessed, evidence `OTHERDIMMARK`), `dotnet.unassessed` (assessed false, evidence `"x"`), `dotnet.blank` (assessed, evidence `"  "`); weaknesses `["Practise eviction.", "OTHERREPORTWEAKMARK", " "]`; strengths `["STRENGTHMARK"]`; recommended practice `PRACTICEMARK`; coverage with `COVERAGEMARK`; one recommendation with `RECOMMARK`; assessed level `LEVELMARK` (in both `ReportDocument.AssessedLevel` and the `assessed_level` column). Use the existing fake AI capture pattern from `Success_per_source_returns_view_and_captured_request_identity`, but with `CreateHost(ai, recordLedger: true)` wherever a test counts ledger rows.

```
Report_items_succeed_with_citation_and_request_identity (one per kind, Theory or four blocks):
  report_dimension dimensionKey " dotnet.caching " -> 200, citations == [{kind "report", sourceId "report:dimension:dotnet.caching", label "Report: Caching evidence"}]
  priority_improvement itemIndex 0 -> "report:priority:1", "Report: priority improvement 1"
  turn_improvement turnId Turn1Id itemIndex 1 -> "report:turn:1:improvement:2", "Report: question 1, improvement 2"
  stronger_answer turnId Turn1Id -> "report:turn:1:stronger", "Report: question 1, stronger answer"
  each: one captured call, OperationId matches ^explainer:report:{InterviewId:D}:simpler:gen:[0-9a-f]{8}$, TaskAlias == TaskAliases.TextEconomy, InterviewId == null; one new ai_usage_ledger row; Cache-Control no-store

Report_prompt_contains_only_the_selected_item:
  turn_improvement Turn1Id index 1 -> prompt contains "Report item: question 1, improvement 2", "Question: Q1 How do you cache?", "Text: Mention TTL."
  prompt contains none of: ANSWERMARK HINTMARK PLANMARK DIRECTIVEMARK STRENGTHMARK PRACTICEMARK COVERAGEMARK RECOMMARK OTHERDIMMARK OTHERQUESTIONMARK OTHERTURNWEAKMARK OTHERREPORTWEAKMARK, nor "Name the trade-off.", nor LEVELMARK, nor one named rubric anchor string read from the seeded interview's published `dotnet-backend-engineer` rubric (pick one band description and assert it is absent)
  report_dimension dotnet.caching -> no "Question:" line; contains "Text: Explained cache-aside."

Report_prompt_escapes_markers:
  seed a weakness and a question containing BeginData / EndData -> prompt lines hold "[data marker removed]"

Report_resolution_404s_precede_validation (body {"mode":"nope"} so validation would fail if reached; assert no AI call each time):
  unknown interview id -> 404 INTERVIEW_NOT_FOUND
  another user's ended interview with a report -> 404 INTERVIEW_NOT_FOUND
  interview status active / abandoned / paused with a completed report row -> 404 REPORT_NOT_FOUND (one interview whose status is changed between cases; `ux_interviews_one_open` allows only one ready/active/paused/interrupted interview per user)
  ended interview with no report row -> 404 REPORT_NOT_FOUND
  latest report pending / failed (older version 1 completed) -> 404 REPORT_NOT_FOUND
  latest completed report with Report JSON "[]" (valid jsonb, deserialization throws JsonException) and with "null" -> 404 REPORT_NOT_FOUND

Report_request_does_not_run_the_sweep:
  same user also has (as its single open interview) an active interview with last_seen_at 2 days ago; successful report-item request; that interview's status is still "active"

Report_validation_collects_field_errors (each: 400, exact error-key set, no AI call):
  {} -> mode, itemKind
  mode "simpler", itemKind "nope" -> itemKind only (no item-field checks)
  report_dimension: dimensionKey null; "unknown"; "dotnet.unassessed"; "dotnet.blank"; "DOTNET.CACHING" -> dimensionKey; valid key + turnId -> turnId; valid key + itemIndex 0 -> itemIndex
  priority_improvement: itemIndex null; -1; 3; 2 (blank entry) -> itemIndex; valid + dimensionKey "x" -> dimensionKey; valid + turnId -> turnId
  turn_improvement: turnId null -> turnId only; unknown turnId with itemIndex 99 -> turnId only; Turn1Id + itemIndex null -> itemIndex; Turn1Id + 2 (blank entry); 3; -1 -> itemIndex; valid + dimensionKey -> dimensionKey
  stronger_answer: turnId null; unknown; Turn2Id (blank ImprovedAnswer) -> turnId; valid + itemIndex 0 -> itemIndex; valid + dimensionKey -> dimensionKey
  each message is "Choose a report item." (mode: "Choose an explanation type.")
  "itemIndex": "1" with priority_improvement binds and returns 200

Report_binding_failures_are_framework_400s (PostRawAsync, no AI call):
  malformed JSON; body "[]"; "turnId": "abc"; "itemIndex": 1.5; "itemIndex": "one" -> 400

Report_consent_and_auth:
  outdated consent version -> 403 CONSENT_REQUIRED, no AI call (after a valid body)
  anonymous -> 401; onboarding not complete -> ONBOARDING_REQUIRED; missing antiforgery token -> 400
  GET, PUT, PATCH, DELETE on the route -> not mapped (405 or 404 as the existing route test asserts)

Report_provider_failure_and_invalid_output:
  `ai.Fail = new AiProviderException()` -> 502 AI_PROVIDER_ERROR, ledger row written (follow Ledger_records_one_row_per_call_and_survives_provider_failure)
  model explanation "" / 2001 chars / citation sourceId "report:priority:9" -> 502 AI_OUTPUT_INVALID

Report_writes_only_ledger_rows:
  SnapshotAsync before/after a success: only AiUsageLedger +1; report Status/Report/UpdatedAt and evaluation rows and interview row unchanged

Report_logs_and_problems_hold_no_content:
  CapturingLoggerProvider logs and every problem body from the 404/400/403/502 cases contain none of the item text or markers
```

Add the new route to the existing `Auth_onboarding_antiforgery_binding_and_routes_are_enforced` `paths` list (about line 85), with a seeded completed report for that user so the `"null"` and `"{}"` payloads reach validation and return the `mode` error.

Also add `Report_null_lists_count_as_empty`: a completed report whose JSON is `{}` -> report_dimension `dimensionKey "x"` gives 400 on `dimensionKey`, priority_improvement `itemIndex 0` gives 400 on `itemIndex` (not 500).

- [ ] **Step 2: See it fail.** `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~ExplainerTests"`. Expected: FAIL (404 on the new route).
- [ ] **Step 3: Implement.**
  - `ReadSnapshotAsync`: user-filtered `db.Interviews.AsNoTracking()` lookup (null → `InterviewErrors.NotFound`); `LatestAsync`; status not `Ended` or no row → `InterviewErrors.ReportNotFound`; row status not `Completed` or `Report` null → `ReportNotFound`; `JsonSerializer.Deserialize<ReportDocument>(row.Report, JsonOptions)` in `try/catch (JsonException)`, null or exception → `ReportNotFound`; normalize per Choices; `Ok(new ReportSnapshot(document, await LoadEvaluationViewsAsync(interviewId, ct)))`. No `sweep.RunAsync`, no `ComparableAsync`.
  - `ExplainReportItemAsync`: return a snapshot failure unchanged (map `DocumentOutcome<ReportSnapshot>.Failed` to `DocumentOutcome<ExplainerView>.Failed` with the same status, code and detail); validate per R3 step 3 and Choices; consent check; build citation, `ExplainerPromptInput(ExplainerSources.Report, mode, title, null, null, null, body, question, null, null, [citation])`; `GenerateAsync(ExplainerPrompts.ReportOperationId(interviewId, mode), …)`.
  - Endpoint `ExplainReportItem(Guid interviewId, ReportExplainerRequestInput? input, HttpContext context, ExplainerService service, CancellationToken ct)` shaped like `ExplainLesson`, mapped in `Map` with `AntiforgerySetup.Filter`.
- [ ] **Step 4: See it pass.** Same command, then `dotnet test -v:q`. Expected: PASS. Commit `task 2: add report item explainer endpoint`.

### Task 3: AI consent bump

**Covers:** R12, R13 (consent tests)
**Risk:** high — changes the AI consent version every user must accept.

**Files:**
- Modify: `web/src/lib/consent/notices.ts`, `web/src/lib/consent/notices.test.ts`
- Modify: `web/src/components/onboarding/onboarding-flow.tsx`, `web/src/components/onboarding/onboarding-flow.test.tsx`
- Modify: `web/src/app/privacy/page.tsx`, `web/src/app/privacy/page.test.tsx`
- Modify: `src/InterviewCoach.Api/appsettings.json`, `deploy/cloudrun.env.json`
- Modify: every file under `tests/`, `web/src/` and `web/e2e/` that `git grep -l 2026-12-22-grounded-explainer -- tests web/src web/e2e` lists, plus `web/e2e/foundation-smoke.spec.ts` and `web/e2e/onboarding-limited.spec.ts`

**Interfaces:**
- Produces: current consent version `2026-12-23-report-explainer`.

- [ ] **Step 1: Write the failing tests.**

```
notices.test.ts:
  getNotice("2026-12-23-report-explainer") is defined; its paragraphs equal getNotice("2026-12-22-grounded-explainer").paragraphs except index 1
  paragraphs[1] contains "the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select,"
  noticeUpdatedLabel("2026-12-23-report-explainer") === "December 23, 2026"
  the existing 2026-12-22 history assertions stay
onboarding-flow.test.tsx: current version fixtures -> new version; "Updated December 23, 2026"; "Notice updated December 23, 2026"; the What-is-sent text check -> "…and the lesson section, reference document or Prep Bank content, or the interview report item, you choose to explain with its explanation type, go to…" (full sentence from the new branch)
privacy/page.test.tsx: "Updated December 23, 2026"
e2e foundation-smoke and onboarding-limited: "Updated December 23, 2026"
backend fixtures (ApiFactory, RequiredConfigTests and every listed test file): current version constant -> "2026-12-23-report-explainer"
```

- [ ] **Step 2: See it fail.** From `web/`: `npx vitest run src/lib/consent src/components/onboarding src/app/privacy`. Expected: FAIL (notice not found).
- [ ] **Step 3: Implement.** Add the new first `notices.ts` entry (copy of the 2026-12-22 entry with the R12 paragraph-2 replacement and its updated date); add the `consentHighlights` branch for the new version (old branch stays); set `privacy/page.tsx` `consentVersion`; set `AiConsent:CurrentVersion` in `appsettings.json` and `AiConsent__CurrentVersion` in `deploy/cloudrun.env.json`; replace the current-version strings in all listed test files. A test that checks the old entry as history keeps the old value. Voice consent strings stay.
- [ ] **Step 4: See it pass.** From `web/`: `npm test`; repo root `dotnet test -v:q`. Expected: PASS. `git grep -n 2026-12-22-grounded-explainer -- tests web/src web/e2e src deploy` lists only history uses (old `notices.ts` entry, old `consentHighlights` branch, `notices.test.ts` history). Commit `task 3: bump AI consent for report explainer`.

### Task 4: Web client, type and error copy

**Covers:** R8, R11
**Files:**
- Modify: `web/src/lib/explainer/types.ts`, `web/src/lib/explainer/client.ts`
- Modify: `web/src/components/explainer/grounded-explainer.tsx`
- Test: `web/src/lib/explainer/explainer-client.test.ts`, `web/src/components/explainer/grounded-explainer.test.tsx`

**Interfaces:**
- Produces: `export type ReportExplainerItem = { itemKind: "report_dimension"; dimensionKey: string } | { itemKind: "priority_improvement"; itemIndex: number } | { itemKind: "turn_improvement"; turnId: string; itemIndex: number } | { itemKind: "stronger_answer"; turnId: string };` in `types.ts`; `export function requestReportItemExplainer(interviewId: string, mode: ExplainerMode, item: ReportExplainerItem): Promise<ExplainerResult>` in `client.ts`.

- [ ] **Step 1: Write the failing tests.**

```
explainer-client.test.ts (follow the existing apiFetch mock):
  each kind -> one apiFetch call to "/api/v1/explainer/interviews/i%2F1/report-items" (interviewId "i/1") with method POST and body JSON exactly { mode, ...item } (e.g. {"mode":"why","itemKind":"turn_improvement","turnId":"t1","itemIndex":0})
  returns the normalized result
grounded-explainer.test.tsx:
  request rejects ApiError(404, "x", "INTERVIEW_NOT_FOUND") / "REPORT_NOT_FOUND" / ApiError(400, "x", "VALIDATION_ERROR", { itemIndex: ["Choose a report item."] }) and the same for itemKind, dimensionKey, turnId -> alert "This report item is no longer available for an explanation."
  existing lesson, reference and Prep Bank messages unchanged
```

- [ ] **Step 2: See it fail.** From `web/`: `npx vitest run src/lib/explainer src/components/explainer`. Expected: FAIL.
- [ ] **Step 3: Implement.** Add the type; `requestReportItemExplainer` calls the private `requestExplainer(url, mode, { mode, ...item })`; in `describeError` add a branch before the final fallback for the two codes or a non-empty field error on any of `itemKind`, `dimensionKey`, `turnId`, `itemIndex`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS. Commit `task 4: add report item explainer client`.

### Task 5: ReportItemExplainer toggle

**Covers:** R9
**Files:**
- Create: `web/src/components/interviews/report-item-explainer.tsx`
- Create: `web/src/components/interviews/report-item-explainer.test.tsx`

**Interfaces:**
- Consumes: `requestReportItemExplainer`, `ReportExplainerItem` (Task 4); `GroundedExplainer`.
- Produces: `export function ReportItemExplainer({ interviewId, item, sourceLabel }: { interviewId: string; item: ReportExplainerItem; sourceLabel: string })`.

- [ ] **Step 1: Write the failing tests** (mock `@/lib/explainer/client`, then `vi.mocked(requestReportItemExplainer).mockResolvedValue({ mode: "simpler", explanation: "x", citations: [{ kind: "report", sourceId: "report:priority:1", label: "Report: priority improvement 1" }] })` after any mock reset, and render inside the same AI-access provider setup as `grounded-explainer.test.tsx`).

```
renders collapsed: button name "Explain this (question 1, stronger answer)", aria-expanded "false", no aria-controls, no button matching /^Explain this simply for/, no request
open: click -> aria-expanded "true", aria-controls equals the panel id, panel holds the mode buttons, still no request
mode click: "Explain this simply for question 1, stronger answer" -> requestReportItemExplainer called once with (interviewId, "simpler", item)
collapse: click toggle again -> panel gone, no extra request
wrapper has class "print:hidden"
AI unavailable (pass the `missingKey` access with `aiAvailable: false` and consent "outdated", as `grounded-explainer.test.tsx` lines ~435-439 do) -> expanded panel shows the AiUnavailableNotice text and mode buttons are disabled
```

- [ ] **Step 2: See it fail.** `npx vitest run src/components/interviews/report-item-explainer.test.tsx`. Expected: FAIL (module not found).
- [ ] **Step 3: Implement** with `useState(false)`, `useId()` for the panel id, `<div className="flex flex-col gap-2 print:hidden">`, the `Button` from Global Constraints with `<span className="sr-only"> ({sourceLabel})</span>`, and `{open && <div id={panelId}><GroundedExplainer sourceLabel={sourceLabel} request={({ mode }) => requestReportItemExplainer(interviewId, mode, item)} /></div>}`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS. Commit `task 5: add report item explainer toggle`.

### Task 6: Placement in the report view

**Covers:** R10
**Files:**
- Modify: `web/src/components/interviews/report-view.tsx`
- Test: `web/src/components/interviews/report-view.test.tsx`

**Interfaces:**
- Consumes: `ReportItemExplainer` (Task 5).

- [ ] **Step 1: Write the failing tests** (add `vi.mock("@/lib/explainer/client")` so `requestReportItemExplainer` is a mock, then `vi.mocked(requestReportItemExplainer).mockResolvedValue({ mode: "simpler", explanation: "x", citations: [{ kind: "report", sourceId: "report:priority:1", label: "Report: priority improvement 1" }] })` after any mock reset; extend the existing completed-report fixture; give it a technical dimension, a language dimension, two priority weaknesses including `"—"`, a turn with weaknesses `["Name the trade-off.", " "]` and a non-blank improved answer, and a turn with a blank improved answer).

```
completed report: toggles named
  "Explain this ({technical displayName} evidence)" x1
  "Explain this ({language displayName} evidence)" x2 (desktop cell and mobile row; jsdom ignores md:hidden)
  "Explain this (priority improvement 1)" x1; none for the "—" weakness
  "Explain this (question {seq}, improvement 1)" x1; none for the blank weakness
  "Explain this (question {seq}, stronger answer)" x1; none for the turn with a blank improved answer
unassessed dimension or dimension with blank evidence -> no toggle for it
pending and failed reports -> no "Explain this (" button at all
`requestReportItemExplainer` not called on load
clicking a priority toggle then "Explain this simply for priority improvement 1" -> requestReportItemExplainer(interviewId, "simpler", { itemKind: "priority_improvement", itemIndex: 0 })
a newer report attempt (different report.id) re-renders toggles collapsed
```

- [ ] **Step 2: See it fail.** `npx vitest run src/components/interviews/report-view.test.tsx`. Expected: FAIL.
- [ ] **Step 3: Implement** per spec R10: place each toggle only when `report?.status === "completed"`; dimension toggles after the `RubricBandExplainer` block (render even when that block is absent), gated on `dimension.assessed && hasSubstance(dimension.evidence)`; priority and per-question weakness `<li>`s use `key={`${index}-${weakness}`}`, keep the bullet span, and wrap text plus toggle in `<div className="flex min-w-0 flex-col gap-2">` when `hasSubstance(weakness)`; the stronger-answer toggle goes after the answer paragraph inside its section; every `ReportItemExplainer` `key` includes `report.id`.
- [ ] **Step 4: See it pass.** Same command, then `npm test`. Expected: PASS. Commit `task 6: place report item explainers`.

### Task 7: Docs and gates

**Covers:** R14
**Files:**
- Modify: `docs/AI_INTEGRATION.md`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/SECURITY_PRIVACY.md`, `docs/DESIGN_SYSTEM.md`, `docs/setup/foundation-setup.md`

- [ ] **Step 1:** `AI_INTEGRATION.md` explainer section: `explainer-2`, the report fields and boundary from R4, the system-instruction sentence; remove "Report-item explainers are deferred.".
- [ ] **Step 2:** `API_SPEC.md` explainer section: the new route, body (`mode`, `itemKind`, `dimensionKey`, `turnId`, `itemIndex`), per-kind rules, errors and citation ids; remove "Report-item explainers are deferred".
- [ ] **Step 3:** `PRODUCT_SPEC.md`: report section and explainer bullets describe the `Explain this` toggles; remove both "report-item explainers are deferred" mentions.
- [ ] **Step 4:** `SECURITY_PRIVACY.md`: consent version `2026-12-23-report-explainer`, the new input category, existing-user re-accept; remove "report items are deferred". `DESIGN_SYSTEM.md`: the `ReportItemExplainer` toggle. `foundation-setup.md`: current consent version where it names it.
- [ ] **Step 5: Run the gates.** Repo root `dotnet test -v:q` (on HTTP 429 rerun with `RateLimiting__Fallback__PermitLimit=100000`); from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Expected: all pass. Commit `task 7: document report item explainer`. In the final report give the integrator: a `DECISION_LOG.md` entry, `GLOSSARY.md` `Explainer Source` gaining `report`, and the `ROADMAP.md` line.
