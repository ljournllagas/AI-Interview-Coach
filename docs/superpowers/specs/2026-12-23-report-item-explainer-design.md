# Report-Item Grounded Explainer (R3-1)

**Tier:** Full · **Status:** approved · **Branch:** feat/r3-report-explainer (from feat/learning-round-3)

**Goal:** An interview report gives dimension evidence, priority improvements, per-question improvements and a stronger answer. The learner cannot ask what one of these items means. The grounded explainer (D-117) explains Study lessons, reference documents and revealed Prep Bank answers only. It deferred report items, because a report also holds the hidden interview plan, directives and rubric instructions. This change adds an explicit-click explainer to four kinds of report items. The server resolves the item from the learner's own latest completed report and sends only that item's text, its label and, for per-question items, the question. Success: the learner opens `Explain this` next to an item, chooses one of the three fixed modes, and gets a short plain-text explanation with a citation back to that report item. Nothing is saved except the existing usage-ledger row.

Product and domain context: `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` §3 R3-1 and §4; `docs/DECISION_LOG.md` D-117; `GLOSSARY.md` (`Report`, `Evaluation`, `Grounded Explainer`, `Explainer Source`); `docs/superpowers/specs/2026-12-22-grounded-explainer-design.md`; `src/InterviewCoach.Infrastructure/Explainer/ExplainerService.cs`; `src/InterviewCoach.Infrastructure/Interviews/ReportService.cs`; `web/src/components/interviews/report-view.tsx`; `web/src/components/explainer/grounded-explainer.tsx`.

**Risk (REQUIRES-HUMAN):** the prompt change (`explainer-2`), the AI consent notice bump (`2026-12-23-report-explainer`), the report-snapshot boundary (which report fields may reach the prompt), the citation rules, and the tests that prove hidden data stays out. No migration, table or persistence change.

**Ownership note:** this branch owns the consent-notice files and every current-consent-version fixture in Wave 1 (handoff §3 R3-1 parallel note). The bump changes one string in many test files that R3-2 and R3-3 also edit (for example `StudyTests.cs`, `PrepBriefTests.cs`), on different lines. The integrator resolves any merge conflict once.

## Requirements

**R1 — Report source and item kinds.** `ExplainerSources` gains `Report = "report"` (added to `All`). A new static class `ReportExplainerItemKinds` in `ExplainerContracts.cs` holds `ReportDimension = "report_dimension"`, `PriorityImprovement = "priority_improvement"`, `TurnImprovement = "turn_improvement"`, `StrongerAnswer = "stronger_answer"` and `All`. A new record in the same file, `ReportExplainerRequestInput(string? Mode, string? ItemKind, string? DimensionKey, Guid? TurnId, int? ItemIndex)` is the request body.

**R2 — Endpoint.** `POST /api/v1/explainer/interviews/{interviewId:guid}/report-items` joins the existing `/api/v1/explainer` group with the same rules as the other explainer routes: authenticated, onboarding-gated, `AntiforgerySetup.Filter`, handler-set `Cache-Control: no-store`, nullable JSON body (a missing body is treated as all-null fields), and `DocumentResults.ToHttp`. It returns `200` with the existing `ExplainerView` shape `{ mode, explanation, citations }`. There is no GET, PUT, PATCH or DELETE route. Malformed JSON, a non-object body, a non-GUID `turnId` (for example `"abc"`) or a non-integer `itemIndex` (for example `1.5` or `"one"`) fails framework binding with the framework's `400` (no field error, no AI call), as for the existing explainer routes. A numeric string such as `"itemIndex": "1"` binds as an integer (the web JSON defaults allow it).

**R3 — Item resolution from the frozen report.** `ReportService` gains `public async Task<DocumentOutcome<ReportSnapshot>> ReadSnapshotAsync(Guid interviewId, CancellationToken ct)`, with `public sealed record ReportSnapshot(ReportDocument Document, IReadOnlyList<ReportEvaluationView> Evaluations)` in `ReportContracts.cs`. It applies the same lookups as `ReadAsync` (the user-filtered interview, the existing private `LatestAsync` and `LoadEvaluationViewsAsync`) but does not run the interview sweep or `ComparableAsync`, and writes nothing. So it explains exactly the text the report page shows, with the report's frozen dimension names. `ExplainerService` gains a `ReportService` constructor parameter (`ReportService` is already registered in `DependencyInjection.cs`). `ReadSnapshotAsync` returns the step 1–2 outcomes itself; `ExplainerService.ExplainReportItemAsync(interviewId, input, ct)` returns them unchanged and does steps 3–5. Order:
1. An unknown interview, another user's interview or a deleted interview gives `404 INTERVIEW_NOT_FOUND`. An interview with any status other than `ended` (ready, active, paused, interrupted, expired or abandoned) or has no report row gives `404 REPORT_NOT_FOUND`.
2. If the latest report row's status is not `completed` (`pending` or `failed`), or its `Report` JSON is null, or `JsonSerializer.Deserialize<ReportDocument>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))` returns null or throws `JsonException`, return `404 REPORT_NOT_FOUND`. Null `Dimensions` or `Weaknesses` lists count as empty, and a null `Evidence` counts as blank. Malformed evaluation `Scores` JSON makes `LoadEvaluationViewsAsync` throw, which gives `500` exactly as the report page does; this change does not alter that.
3. Validate the request, collecting all field errors into one `400` validation problem:
   - `mode`: trimmed, ordinal allowlist (`ExplainerRules.TryNormalizeMode`); else `"Choose an explanation type."`
   - `itemKind`: trimmed, ordinal match in `ReportExplainerItemKinds.All`; else `"Choose a report item."` on `itemKind`. If `itemKind` is invalid, no item-field check runs.
   - Item fields, each failure `"Choose a report item."` on the named field:
     - `report_dimension`: `dimensionKey` (trimmed, ordinal; null fails on `dimensionKey`) must name a dimension in `ReportDocument.Dimensions` with `Assessed == true` and non-blank `Evidence`. `turnId` and `itemIndex` must be null.
     - `priority_improvement`: `itemIndex` must be a valid 0-based index into `ReportDocument.Weaknesses`, and that entry must be non-blank. `dimensionKey` and `turnId` must be null.
     - `turn_improvement`: `turnId` must match a `ReportEvaluationView.TurnId` in the snapshot's `Evaluations`; `itemIndex` must be a valid 0-based index into that evaluation's `Weaknesses`, with a non-blank entry. If `turnId` is null or matches no evaluation, only `turnId` fails and `itemIndex` is not checked. A null `itemIndex` fails on `itemIndex`. `dimensionKey` must be null.
     - `stronger_answer`: `turnId` must match an evaluation whose `ImprovedAnswer` is non-blank. `dimensionKey` and `itemIndex` must be null.
     - A non-null field that the kind does not use fails on that field.
4. Consent must be `AiConsentState.Current`; else `403 CONSENT_REQUIRED` (checked after the source and the request are valid, as for the other sources).
5. One AI call through the existing `GenerateAsync` path (`TaskAliases.TextEconomy`, `InterviewId = null` monthly budget guard with no reservation or protected override), then `ExplainerValidation.Normalize` (`502 AI_OUTPUT_INVALID` when nothing valid remains). Operation id: `explainer:report:{interviewId:D}:{mode}:gen:{8 hex}`.

**R4 — Prompt input allowlist.** For source `report`, `ExplainerPromptInput` carries only:
- `Title`: the item label, which is the unclipped R5 label text without the `Report: ` prefix (for example `question 3, improvement 2`), cap 500.
- `Question`: the turn's question for `turn_improvement` and `stronger_answer`; null for the other kinds. Cap 2000.
- `Body`: the item text: the dimension `Evidence`, the selected report weakness, the selected turn weakness, or the turn `ImprovedAnswer`. Cap 4000.
- All other `ExplainerPromptInput` fields are null.
- The caps add up to more than the 6000-character field budget, so with a long question the existing budget loop clips `Text`; tests must not expect the full 4000-character body in that case.

`ExplainerPrompts.Fields` gains a `report` case that emits, inside the existing fenced untrusted-data block and 6000-character budget, the lines `Report item: {Title}`, then `Question: {Question}` only when `Question` is non-null, then `Text: {Body}`. `Source type: report.` comes from the existing line. Marker escaping (`[data marker removed]`) applies to every field as today. The prompt never contains the learner's answer or transcript, learning-mode hint exchanges, the interview plan, directives, rubric anchors or instructions, scores, the judged or assessed level, strengths, recommended practice, coverage, recommendations, other dimensions' evidence, other turns, other report items, internal ids, other users' data or PII beyond what the selected item text itself contains.

**R5 — Citation.** The single allowed citation comes from `ExplainerRules.CreateCitation("report", sourceId, label)`. The source id holds no internal id:

| Kind | `sourceId` | Label |
|---|---|---|
| `report_dimension` | `report:dimension:{dimensionKey}` | `Report: {DisplayName} evidence` |
| `priority_improvement` | `report:priority:{itemIndex + 1}` | `Report: priority improvement {itemIndex + 1}` |
| `turn_improvement` | `report:turn:{Sequence}:improvement:{itemIndex + 1}` | `Report: question {Sequence}, improvement {itemIndex + 1}` |
| `stronger_answer` | `report:turn:{Sequence}:stronger` | `Report: question {Sequence}, stronger answer` |

`Sequence` is the turn's `ReportEvaluationView.Sequence`. Validation keeps the existing rules (only allowed source ids, at least one, at most 4).

**R6 — Prompt version and system instruction.** `ExplainerPrompts.PromptVersion` becomes `explainer-2`. `SystemInstruction` starts `"You explain one selected piece of study content or interview report feedback for a learner. "` instead of `"You explain one selected piece of study content for a learner. "`, and adds, before the citation sentence, `"For interview report feedback, explain the supplied feedback only; do not score the answer again, do not judge the learner, and do not add new feedback. "`. The rest of the instruction, the schema and the user-content header are unchanged. Lesson, reference and Prep Bank requests keep their fields and behaviour.

**R7 — No side effects.** A report-item request does not run the interview sweep (R3) and writes only the provider's existing `ai_usage_ledger` row (one per provider call; validation, source and consent rejections write none). It does not change the report, evaluations, interview, mastery, Proficiency, Learning Plan, review state, recommendations or any other table, and it logs no content, mode or output. Problem Details carry fixed messages only.

**R8 — Web client.** `web/src/lib/explainer/client.ts` exports `requestReportItemExplainer(interviewId, mode, item)`, where `item` is `{ itemKind: "report_dimension"; dimensionKey: string } | { itemKind: "priority_improvement"; itemIndex: number } | { itemKind: "turn_improvement"; turnId: string; itemIndex: number } | { itemKind: "stronger_answer"; turnId: string }`. It POSTs `{ mode, ...item }` (only the fields of that kind) to `/api/v1/explainer/interviews/{encodeURIComponent(interviewId)}/report-items` through the existing private `requestExplainer`, and returns the normalized `ExplainerResult`. The type is exported from `web/src/lib/explainer/types.ts` as `ReportExplainerItem`.

**R9 — Toggle component.** A new `ReportItemExplainer({ interviewId, item, sourceLabel })` in `web/src/components/interviews/report-item-explainer.tsx`:
- Renders `<Button type="button" variant="outline" size="sm" className="min-h-11 w-fit">` with visible text `Explain this` and a visually hidden ` ({sourceLabel})`, so its accessible name is `Explain this ({sourceLabel})`. It has `aria-expanded` and `aria-controls={open ? panelId : undefined}` (panel id from `useId`), as in `glossary-term.tsx`.
- When expanded, renders `GroundedExplainer` with `sourceLabel` and `request={({ mode }) => requestReportItemExplainer(interviewId, mode, item)}` inside the controlled panel. Collapsing unmounts it (the existing stale-request guard drops a late response). Opening or collapsing makes no request.
- Its wrapper has `print:hidden`, so a printed report shows no explainer controls.
- It renders whatever the AI access state is. When AI is unavailable (no key, outdated or withdrawn consent), the expanded `GroundedExplainer` shows its existing `AiUnavailableNotice` with disabled mode buttons.

**R10 — Placement in `report-view.tsx`.** Only when `report?.status === "completed"`. Text checks use the file's existing `hasSubstance`. Where a toggle sits in a bullet `<li>` (`flex gap-2`), the item text and the toggle stack in a column (`flex min-w-0 flex-col gap-2`) beside the bullet, so an expanded explainer keeps the full width at 320 px. Those `<li>` elements use index-based keys (`${index}-${text}`) instead of `key={weakness}`. `sourceLabel` values (the same text as the R4 Title):
- Technical dimension evidence (the evidence paragraph per dimension): after the existing `RubricBandExplainer` (which follows the evidence and its `View evidence` / `View questions` link), for each dimension with `assessed` and `hasSubstance(evidence)`; item `{ itemKind: "report_dimension", dimensionKey: dimension.key }`; label `{displayName} evidence`.
- Language and delivery dimension evidence: in both the desktop cell and the mobile row, after `RubricBandExplainer`, the same way the evidence and the rubric guidance already render twice, with the same item and label rules.
- Priority improvements: inside each `<li>` of `reportDocument.weaknesses`, after the text; item `{ itemKind: "priority_improvement", itemIndex: index }`; label `priority improvement {index + 1}`. Only for a weakness with `hasSubstance`.
- Per-question `What to improve`: inside each `<li>` of `evaluation.weaknesses`; item `{ itemKind: "turn_improvement", turnId: evaluation.turnId, itemIndex: index }`; label `question {evaluation.sequence}, improvement {index + 1}`. Only for a weakness with `hasSubstance`.
- `Stronger answer`: inside its section (which already renders only when `hasSubstance(evaluation.improvedAnswer)`), after the answer paragraph; item `{ itemKind: "stronger_answer", turnId: evaluation.turnId }`; label `question {evaluation.sequence}, stronger answer`.
- Each `ReportItemExplainer` gets a React `key` that includes `report.id`, so a newer report attempt resets every toggle.
- No explainer renders for a pending, failed or missing report, an unassessed dimension, or evidence, a weakness or a stronger answer without `hasSubstance`.
- Web tests find two toggles per language dimension, because jsdom ignores `md:hidden`.

**R11 — Error copy.** `describeError` in `grounded-explainer.tsx` maps `INTERVIEW_NOT_FOUND`, `REPORT_NOT_FOUND`, and a field error on `itemKind`, `dimensionKey`, `turnId` or `itemIndex` to `"This report item is no longer available for an explanation."`. The other mappings are unchanged.

**R12 — AI consent bump.** The current AI consent version becomes `2026-12-23-report-explainer`:
- `web/src/lib/consent/notices.ts`: a new first entry `2026-12-23-report-explainer` equal to `2026-12-22-grounded-explainer` except paragraph 2, which replaces `"the lesson section, reference document or Prep Bank question, model answer and rubric signal you choose to explain together with the explanation type you select,"` with `"the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select,"`. The `2026-12-22-grounded-explainer` entry stays as history.
- `web/src/components/onboarding/onboarding-flow.tsx`: a new `consentHighlights` branch for `2026-12-23-report-explainer` whose `What is sent` text adds `", or the interview report item"` after `"Prep Bank content"`, so it reads `"…and the lesson section, reference document or Prep Bank content, or the interview report item, you choose to explain with its explanation type, go to…"`. The old branch stays.
- `web/src/app/privacy/page.tsx`: `consentVersion` becomes `2026-12-23-report-explainer`.
- `src/InterviewCoach.Api/appsettings.json` (`AiConsent:CurrentVersion`) and `deploy/cloudrun.env.json` (`AiConsent__CurrentVersion`) become `2026-12-23-report-explainer`.
- Every backend, unit, web and e2e test fixture that names `2026-12-22-grounded-explainer` as the current version changes to the new version (find them with `git grep -l 2026-12-22-grounded-explainer -- tests web/src web/e2e`). A test that checks the old entry as history keeps the old value.
- Also update the tests that check the notice date or highlight text without naming the version: `web/e2e/foundation-smoke.spec.ts`, `web/e2e/onboarding-limited.spec.ts`, `web/src/app/privacy/page.test.tsx` and `web/src/components/onboarding/onboarding-flow.test.tsx` (dates become `December 23, 2026`; the old `What is sent` text check becomes the new highlight). `notices.test.ts` keeps the old date as history.
- Voice consent stays `2026-12-19-user-keys`.
- Existing users: every user who accepted `2026-12-22-grounded-explainer` becomes `outdated`, so every AI feature returns `403 CONSENT_REQUIRED` until they accept the new notice, as after each earlier bump. Key-free features keep working.
- Deploy order: API and web ship in the same release (the web has the new `notices.ts` entry and the toggles; the API has the route and the config change). A version with no notice entry keeps AI off.
- Rollback: reverting the config to `2026-12-22-grounded-explainer` makes users who accepted only the new version `outdated` again; they accept the old notice once. No data changes.

**R13 — Tests.** Backend integration tests in `tests/InterviewCoach.IntegrationTests/Explainer/ExplainerTests.cs`, unit tests in `tests/InterviewCoach.UnitTests/Explainer/ExplainerPromptsTests.cs`, and web tests for the client, the toggle, `report-view.tsx` and `describeError`. They must include:
- each item kind succeeds with one AI call, one ledger row, the R5 citation, an operation id matching `^explainer:report:{interviewId:D}:{mode}:gen:[0-9a-f]{8}$`, `TaskAliases.TextEconomy` and `InterviewId == null`;
- boundary: seed a distinct marker string in each excluded field (learner answer, a hint exchange, plan, directive, rubric text, strengths, recommended practice, coverage, recommendations, assessed level, another dimension's evidence, another turn's question and weaknesses, another report weakness) and assert every marker is absent from the captured prompt, while the item text, label and (turn items) question are present;
- `[data marker removed]` escaping in Title, Question and Body;
- seeded markers are absent from captured logs and from every Problem Details body;
- another user's interview, an unknown interview, an active or abandoned interview, a pending or failed report, and a malformed stored report → 404 with the R3 code and no AI call;
- a user with a stale open interview: the request leaves that interview's status unchanged (no sweep);
- every invalid field case in R3 step 3 → 400 on the named field and no AI call; malformed JSON, a non-object body, a non-GUID `turnId` and a non-integer `itemIndex` → framework 400 and no AI call;
- outdated consent → 403 and no AI call; anonymous → 401; onboarding not complete → `ONBOARDING_REQUIRED`; missing antiforgery token → 400; responses carry `Cache-Control: no-store`; GET, PUT, PATCH and DELETE on the route are not mapped;
- provider failure → 502 `AI_PROVIDER_ERROR` with the ledger row still written; blank, too-long or wrong-`sourceId` output → 502 `AI_OUTPUT_INVALID`;
- the report, evaluations and interview rows are unchanged after a request;
- unit: the `report` fields case with and without `Question`; `PromptVersion == "explainer-2"` (update the existing `explainer-1` assertion at `ExplainerPromptsTests.cs:39`); the new system-instruction sentences (update the existing system-instruction assertions); `ExplainerRulesTests` `All` assertion includes `report`; `notices.test.ts`: `getNotice("2026-12-23-report-explainer")` matches the `2026-12-22-grounded-explainer` entry except paragraph 2, which holds the R12 text, and `noticeUpdatedLabel` returns `December 23, 2026`;
- web: no request on report load, on toggle open or on collapse; one POST with the R8 URL and body per mode click; the R11 message; no toggle for pending reports or for items without `hasSubstance`; the toggle's accessible name and `aria-expanded`.

**R14 — Docs.** Update `docs/AI_INTEGRATION.md` (explainer prompt section: `explainer-2`, the report fields, the boundary; remove "Report-item explainers are deferred."), `docs/API_SPEC.md` (the new route, body, errors; remove "Report-item explainers are deferred"), `docs/PRODUCT_SPEC.md` (report section and the explainer bullets; remove the two "report-item explainers are deferred" mentions), `docs/SECURITY_PRIVACY.md` (consent version and the new input category; remove "report items are deferred"), `docs/DESIGN_SYSTEM.md` (the `ReportItemExplainer` toggle), and `docs/setup/foundation-setup.md` (current consent version, if it names it). The worker reports the `DECISION_LOG.md`, `GLOSSARY.md` (`Explainer Source` gains `report`) and `ROADMAP.md` text for the integrator.

## Decisions

- Explain four item kinds: dimension evidence, priority improvements, per-question improvements, stronger answer. (default) These are the handoff's required items; the optional `What worked` items are cut.
- One new route with an `itemKind` body field, not one route per kind. (default) One handler and one validation path.
- Read through a new `ReportService.ReadSnapshotAsync` that reuses `ReadAsync`'s lookups without the sweep or comparables. (default) The explained text is the same text the report page shows, the request writes nothing, and a click does not load every ended interview.
- Item addresses are the dimension key, a 0-based index and the turn id in the request; citations use the dimension key, a 1-based number and the question sequence. (default) The request can address an item exactly; the citation holds no internal id.
- Omit the dimension score from the prompt. (default) The evidence text carries the meaning; fewer fields means a smaller boundary to review.
- No current rubric band text in the prompt. (default) Rubric text is the current published profile, not the frozen report, and the handoff forbids raw rubric instructions.
- Bump the prompt to `explainer-2` and broaden the system instruction. (default) The instruction said "study content" only; the new sentence stops re-scoring and new feedback.
- Bump AI consent to `2026-12-23-report-explainer`. (default) The current notice lists explained content precisely and does not name report items; D-117 bumped for the same reason.
- A collapsed `Explain this` toggle per item instead of an always-open explainer. (default) A report can hold 20 or more items; three mode buttons and helper text per item would bury the report.
- Language dimensions render the toggle twice (desktop cell, mobile row). (default) This follows how the evidence and rubric guidance already render in that table.
- `InterviewId = null` for the AI call. (default) The interview has ended; the explainer uses the monthly budget guard like the other explainer sources.
- No new rate limit. (default) Same as D-117: the authenticated fallback limiter, the monthly budget guard and one in-flight request per component.

## Out of scope

- `What worked` (strengths) items, per-question dimension evidence, the overall summary, recommended practice, coverage, comparables and the answer diff.
- Practice Drill evaluations, Prep Brief items and answer-coach feedback.
- Follow-up questions, free-form input, chat history, streaming and saving explanations.
- Any change to report generation, evaluations, the report prompt or the report page layout beyond the toggles.
- A migration, table or persistence change.
- Editing `docs/DECISION_LOG.md`, `GLOSSARY.md`, `docs/ROADMAP.md` or the handoff (the integrator does it).
