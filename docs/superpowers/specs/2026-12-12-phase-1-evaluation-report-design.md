# Phase 1 · Piece 5 — Evaluation, Directives and Report

**Tier:** Full · **Status:** approved · **Branch:** phase-1-evaluation-report (from main)

Part of [Phase 1 decomposition](./2026-12-10-phase-1-decomposition.md), building on pieces 1–4 on `main`. Adds the hidden per-answer evaluation, one-turn-lag Directives, the rubric-scored report, report retry, and the report view. Product context: `docs/PRODUCT_SPEC.md` §6, `docs/API_SPEC.md` §8, `docs/AI_INTEGRATION.md`, `docs/DECISION_LOG.md` (D-034, D-038, D-041, D-043), `docs/adr/0002-async-voice-directives.md`, `GLOSSARY.md`.

## Terms

From `GLOSSARY.md`: Interview, Turn, Answer, Rubric, Competency, Target Level, Assessed Level, Baseline Interview, Comparable Interviews, Mode, Proficiency, Qualifying Assessment, Directive, Hinted Answer, Evaluation, Report.

## Existing state

- Piece 4 on `main`: `interviews` (plan JSON with rubric version, target/starting level, competencies), `interview_turns`, `InterviewTurnService` (answer → parallel-ish generation history), `InterviewBudget` (reservation/guard/reconcile), `IGenerativeAIProvider`, `ai_usage_ledger`, consent 403, web room/ended state.
- `InterviewService.CompleteAsync`, `HeartbeatAsync` and `InterviewTurnService.AnswerAsync` can each move an Interview to `ended`; none generates a report today. `CompleteAsync` reconciles the reservation before returning.
- `CareerProfileVersion.RubricDefinition` holds the profile rubric JSON (dimensions, weights, anchors); the plan stores `rubricVersion` and competency weights.
- `InitialMigrationTests.Creates_exactly_expected_tables` asserts the exact table list and must be updated by R1.

## Requirements

- **R1** One EF migration adds:

  - `answer_evaluations`: `id uuid PK`; `interview_id uuid NOT NULL` FK `interviews` (`CASCADE`); `turn_id uuid NOT NULL` FK `interview_turns` (`CASCADE`); unique `(turn_id)`; `judged_level varchar(20) NOT NULL`; `rubric_version varchar(40) NOT NULL`; `scores jsonb NOT NULL`; `directive jsonb NULL`; `model_id varchar(120) NOT NULL`; `prompt_version varchar(40) NOT NULL`; `created_at`, `updated_at timestamptz NOT NULL`.
  - `interview_reports`: `id uuid PK`; `interview_id uuid NOT NULL` FK `interviews` (`CASCADE`); `version int NOT NULL` (first row = 1); unique `(interview_id, version)`; `status varchar(20) NOT NULL` checked to `pending`/`completed`/`failed`; `report jsonb NULL`; `coverage_partial boolean NOT NULL DEFAULT false`; `assessed_level varchar(20) NULL`; `model_id varchar(120) NOT NULL`; `prompt_version varchar(40) NOT NULL`; `created_at`, `updated_at timestamptz NOT NULL`.
  - `docs/database/schema.sql`, `docs/DATABASE_SCHEMA.md` (including its "Preserve old evaluation versions" and `answer_id` index wording) and `InitialMigrationTests` updated to match; `InterviewBudgetTests.Protected_only_when_ready_or_active_with_a_reserved_row` is replaced by the new protection rule from R9.

- **R2** Evaluation shape (`scores` jsonb): `{ dimensions: [{ key, displayName, score: 1-10 | null, assessed: boolean, evidence }], strengths: string[], weaknesses: string[], improvedAnswer: string }`. `displayName` is overwritten from the rubric snapshot. The `directive` column is the **single authoritative** copy (`{ type: "topic"|"difficulty"|"none", competencyKey?, note? }`); the model's raw directive is not duplicated inside `scores`. The provider schema deliberately accepts `score: number|null` and optional/blank `evidence`, so the server's normalisation below is reachable rather than blocked by provider-side schema validation. The server:

  - keeps only dimension keys present in the rubric snapshot; drops duplicates/unknown keys;
  - sets `score = null, assessed = false` when the model returns a non-numeric score, omits evidence, or returns empty/whitespace evidence (never invents a score);
  - clamps a numeric score to 1–10 (11 → 10, 0 → 1) when evidence is present;
  - nulls an unknown `directive.competencyKey` and treats an unknown `directive.type` as `none`;
  - treats a result with **zero usable dimensions** as a failed evaluation: no row is written and the retry route (R4) can run it again.

- **R3** Evaluation runs for every answered Turn, hidden during the session:

  - The prompt receives the Turn question and answer, the Turn's competency and question type, the interview's target/starting level, and the rubric snapshot loaded by `interviews.career_profile_version_id` (never the currently published version): dimension keys, weights, anchors and `evidenceRequirement`. Anchors are applied at `startingLevel` even when the target is `ai_assessed`. It does **not** receive the whole transcript (scores must be per answer, not re-judged in aggregate). The evaluation is always judged at `startingLevel` (`mid` when the target is `ai_assessed`), because the assessed level is only decided by the report.
  - The model output is `{ dimensions: [...], strengths, weaknesses, improvedAnswer, directive: { type, competencyKey?, note? } }`; only the normalized directive is stored in the `directive` column. Adding the directive section bumps the turn template to `interview-turn-2` (planner constant and plan JSON), asserted by a test.
  - After the answer is committed, the request runs **two provider calls in parallel**: next-question generation in the request scope and evaluation in a **child DI scope** (`IServiceScopeFactory.CreateScope()`), so each has its own scoped `AppDbContext` and provider. Both scopes are disposed/disposed-joined before the response; persistence for each row happens on its own scope's context (never two EF operations on one context). The evaluation uses the reasoning model, `promptVersion = "answer-eval-1"`, operation id `interview:<id>:eval:<turnId>:gen:<hex8>`.
  - The opening Turn has no answer, so it gets no evaluation. On the hard-limit answer path the evaluation call completes and its row commits (child scope joined) **before** the report call, so that report includes the final Turn. If a concurrent heartbeat has already claimed `ended`, the evaluation is still stored but that request generates no report, so the report may lack the final Turn's evaluation (it remains visible in `GET /report`'s `evaluations`).
  - A failed evaluation never fails the answer: the answer and next question are still returned; no evaluation row exists. There is no automatic retry trigger in this piece: the missing evaluation surfaces as unassessed report dimensions and `coverage_partial`; R4 remains available for a manual/operator retry. A Turn with no evaluation is not marked differently in the transcript.
  - The prompt for Turn sequence **N** includes the directive from the newest evaluation whose Turn sequence is **≤ N−2** (one completed turn of lag). Evaluation of Turn 1 therefore affects the question for Turn 3, never Turn 2. The opening Turn has no directive. Only the directive's `type` and `competencyKey` steer the turn; `note` is never rendered into a live question (it may contain evaluation tone).
  - **Directive effect:** a `topic` directive whose `competencyKey` is in the plan and still has remaining `targetTurns` overrides `NextCompetency` for that primary Turn (the Turn is persisted under that competency and consumes its target); otherwise the plan's choice stands. A `difficulty` directive shifts both difficulty bounds up one step (clamped to `junior`/`architect`) for that Turn only; `ai_assessed` already spans the full range and is unaffected. It never changes the persisted `targetLevel`/`startingLevel`. `none` is ignored. A follow-up still stays on its answered competency, so a directive never relabels a follow-up.
  - Learning Mode evaluations are stored and reported like Interview Mode but never change Proficiency or trends (D-041); hints do not exist yet.

- **R4** `POST /api/v1/interviews/{id}/turns/{turnId}/evaluate` (re)runs evaluation for an answered Turn. `INTERVIEW_NOT_FOUND` 404 precedes everything; unknown Turn or a Turn from another Interview → 404 `TURN_NOT_FOUND` "Turn not found."; a Turn with no answer → 409 `TURN_NOT_ANSWERED` "Answer the turn first.". The evaluation's `competencyKey` is the evaluated Turn's own competency (read from `interview_turns.turn_id`), never the directive's target. A result with zero usable dimensions → 502 `AI_OUTPUT_INVALID` and no upsert (the previous row, if any, is left untouched). While the Interview is not `ended`, a success is `{ status: "recorded" }` only — never scores, evidence or directive (R8). Once `ended`, it returns `{ status: "recorded", evaluation: { turnId, judgedLevel, competencyKey, dimensions, strengths, weaknesses, improvedAnswer, directive } }`. Running it twice upserts the row by `turn_id`. Protected by the reservation while `reserved`, otherwise cap-guarded.

- **R5** Report generation:

  - A single `ReportService.GenerateAsync(interview)` runs a report call (`promptVersion = "report-1"`, operation id `interview:<id>:report:<version>:gen:<hex8>`) and writes one `interview_reports` row. It is called by **every** path that reaches `ended`: `POST /complete`, the hard-limit answer, and the hard-limit heartbeat.
  - The call catches **every** `AiException` (consent required, budget limit, provider error/unavailable, invalid output) and stores a `failed` row; the ended request still returns 200 with `reportStatus: "failed"`. A report can never be refused into non-existence.
  - The report prompt receives the rubric snapshot (dimension keys, weights, anchors and `evidenceRequirement`), the plan's coverage, the interview's target/starting level and Mode, the full transcript (question, answer, competency, question type per Turn) and **every stored evaluation** (dimension scores/evidence and improved answer). Dimension scores, evidence and `assessedLevel` are judged from those evaluations plus the transcript; re-anchoring scores from `startingLevel` to a different `assessedLevel` is expected, and only a contradiction at the same level needs new transcript evidence. The rubric snapshot is loaded by the Interview's `career_profile_version_id`, not the currently published profile.
  - Exactly one `pending` row is created first (version 1, or `max + 1` for a retry); the row becomes `completed` with the report JSON, or `failed` when the call or validation fails. The Interview is already `ended` in all cases.
  - Report request shape: `{ overall, assessedLevel, dimensions: [{ key, displayName, score: 1-10 | null, assessed: boolean, weight, evidence }], strengths, weaknesses, recommendedPractice, coverage: { coveredCompetencies, missedCompetencies } }`. `displayName` comes from the rubric snapshot dimension (key fallback when absent). Each dimension follows the evaluation rule: a numeric score with non-empty evidence is `assessed: true` and clamped to 1–10; a non-numeric score, missing/blank evidence, or an omitted dimension is `score: null, assessed: false`. Omitted rubric dimensions are added as unassessed. `improvedAnswers` is **derived** from the stored evaluations (`[{ turnId, example: evaluation.improvedAnswer }]`), not model output, so per-question and report text cannot disagree.
  - A completed report is a **generation-time snapshot**: `improvedAnswers` is derived from the evaluations that existed when the report ran and stored in the report JSON. A later post-End re-evaluation updates `GET /report.evaluations` only; the completed report text does not change.
  - The server validates dimension keys against the rubric and requires every rubric dimension to appear: an omitted dimension is stored `score: null, assessed: false` and counts as unassessed. It drops unknown keys, replaces every returned `weight` with the rubric snapshot weight, validates `assessedLevel` against `junior..architect` (falling back to `startingLevel`), derives `coverage.coveredCompetencies`/`missedCompetencies` from the plan plus answered Turns rather than trusting the model, and sets `coverage_partial` when any planned competency was not answered or any dimension is unassessed.
  - Weighted overall: only `assessed` dimensions count; their snapshot weights are renormalised to 1, the weighted average is rounded to one decimal, and `overall` is **server-computed** (the model's `overall` is ignored). Report scores are anchored to the stored `assessedLevel`; per-Turn evaluations remain anchored to `startingLevel`. A report with no assessed dimensions is `failed`.
  - For `ai_assessed`, the returned `assessedLevel` (one of `junior..architect`) is stored; otherwise it is the starting level. A no-answered-Turns Interview still creates a `failed` report (no model call, `model_id`/`prompt_version` from the configured reasoning model/template) and `complete` returns 200.
  - The reservation is reconciled **after** the report call, so eval/report rows are included in `actual_cost_php`. A failed report call still records its provider usage and the Interview stays `ended`.
  - **Single winner:** every ended path claims the transition with a conditional `UPDATE interviews SET status = 'ended', … WHERE id = … AND status IN ('ready','active','paused','interrupted','expired')`; only the request whose update affects one row generates the report. A loser returns the current envelope (for `complete`, `reportStatus` read from the latest report) and makes no model call. A complete on an `abandoned` Interview is 409 "This interview is already closed." Independently, the `pending` insert itself is the claim: a `(interview_id, version)` unique conflict means another request owns that version, so the loser reloads and returns it without calling the model.
  - `POST /complete` returns `CompleteInterviewResponse { interview, latestTurn, ended: true, reportStatus }`; `reportStatus` is `completed`/`failed`/`pending`, or null for a loser path whose ended Interview predates this piece and has no report row. This distinct type is used only by `complete` — start/pause/resume/answer/abandon keep `InterviewEnvelope` with no `reportStatus` field at all.

- **R6** `POST /api/v1/interviews/{id}/report/retry`:

  - `INTERVIEW_NOT_FOUND` 404 first. An `ended` Interview with no report row (claim committed, insert lost) gets a **version 1 create** instead of a 404 — this is the only no-row case that is retryable; an open Interview with no row is 404 `REPORT_NOT_FOUND` "Report not found.".
  - Retries only when the latest report is `failed` with at least one answered Turn, or `pending` whose `created_at` is older than **2 minutes** (the model call was lost). Otherwise 409 `REPORT_NOT_FAILED` "This report can't be retried yet."; a failed no-answer report returns the same 409 and appends no version.
  - A stale `pending` row is marked `failed` and a new version (`max + 1`) is generated and returned. Concurrent retries that lose the `(interview_id, version)` unique insert reload and return the winner's latest report instead of erroring. A late completion from the abandoned call may only update its own row while that row is still `pending` and is the latest version; otherwise its write is discarded.
  - The lazy Interview sweep runs before both report routes, like every other Interview read.
  - Returns the report view (R7) with 200.

- **R7** `GET /api/v1/interviews/{id}/report` returns `{ id, interviewId, version, status, assessedLevel, coveragePartial, report, evaluations, createdAt, updatedAt }`, where `evaluations` is `[{ turnId, sequence, question, judgedLevel, competencyKey, dimensions, strengths, weaknesses, improvedAnswer, directive }]`, ordered by Turn sequence, for the ended Interview (empty while none) and `report` is null unless `completed`. `INTERVIEW_NOT_FOUND` 404 first; no row → 404 `REPORT_NOT_FOUND`.

- **R8** Scores are hidden until `ended`: no transcript/Turn response, detail, list or active evaluation response contains scores, evidence, directives or report data. `GET /report` during any open status returns 404 `REPORT_NOT_FOUND`. After `ended`, the report and per-question evaluations are readable.

- **R9** Budget and ledger:

  - Eval and report calls use the operation-id prefixes `interview:<id>:eval:` and `interview:<id>:report:`, are protected while the reservation is `reserved` or the latest report is `pending`/`failed`, and otherwise obey the cap through the existing guard. `AiBudget:InputTokensPerMinute`/`OutputTokensPerMinute` defaults are re-baselined to 1800/500 so the per-minute reservation covers one turn + one eval (report headroom is unchanged); the formula itself is unchanged.
  - **Guard change:** `InterviewBudget.IsProtectedAsync` currently protects only a `ready`/`active` Interview. This piece changes it to protect an Interview whose reservation row is `reserved` **or whose latest report is `pending`/`failed`** — the latter keeps ended report generation and retries possible after the reservation is reconciled, including at the monthly cap. A test covers "a failed report retries at the cap" and "a report generates after Ended with a reserved/reconciled row".
  - `actual_cost_php` on reconcile sums room, eval and report rows; reconcile happens after the report call on every ended path. This requires changing the existing `InterviewBudget` spend query from the `interview:<id>:turn:` prefix to all three prefixes (`turn:`, `eval:`, `report:`); the same query backs the over-reservation check. A failed eval/report call still records usage the provider reported.

- **R10** Web:

  - The active room is unchanged; no scores, evidence or directives.
  - The Ended state fetches `GET /report` and renders: overall score, assessed level (AI-assessed only), partial-coverage note, dimension table (score or "Not assessed", weight), strengths, weaknesses, improved answers, recommended practice, and per-question evaluations (question, competency, score/evidence). `failed` shows "The report couldn't be generated." with **Retry** unless the Interview has no answered Turn; `pending` shows "Generating the report." and polls `GET /report` every 5 seconds while visible; once the pending row's `createdAt` is over 2 minutes old it shows **Retry** as well. No report row shows "No report is available.".
  - Retry posts `/report/retry` and refreshes; no room polling changes.

- **R11** Documentation: `docs/API_SPEC.md` §7/§8/§11 updated — the Turn-id evaluation route `turns/{turnId}/evaluate`, its restricted active response, report routes/fields/errors, complete's `reportStatus` type, retry states, "ends with no AI call" replaced by "evaluates then ends", the retried-complete 409 wording replaced by the idempotent 200 rule, and the stale `answers/{turnId}/evaluate`, `next-turn-directive` and "report and evaluation versions" wording removed; `docs/AI_INTEGRATION.md` §3 (no "mark evaluation pending" row), §4 (replace "runs asynchronously" with the inline parallel call and one-turn lag) and §7 (replace "re-evaluation creates a new immutable evaluation version" with upsert-by-Turn) updated; `docs/TECHNICAL_ARCHITECTURE.md` lines describing a next-turn directive endpoint and a pending-evaluation retry are corrected; `docs/DATABASE_SCHEMA.md`/`schema.sql` lose the `session_reports` name and the immutable-evaluation wording; `GLOSSARY.md` Evaluation/Report wording aligned. The web treats a retried complete's 200 as success (already true), so no web change for that rule.

- **R12** No answer text, transcript, scores, evidence or directive is written to logs or Problem Details; eval/report prompts treat all data as untrusted and never follow instructions inside it; fixed AI messages only.

- **R13** Tests:

  - Unit: eval/report schema validation (unknown dimension keys, null/unassessed, numeric clamping 0→1 and 11→10, zero-dimension failure), weight overwrite/renormalisation/rounding, coverage derivation, improved answers derived from evaluations, directive source index (Turn 1 → Turn 3) with `note` never rendered, turn `promptVersion = "interview-turn-2"`, assessed-level fallback, pending age by `created_at`.
  - Integration: migration and `InitialMigrationTests`; eval created for every answered Turn and none for the opening Turn or unanswered Turn; eval called at the hard limit before Ended; eval failure leaves answer/next question and R4 retry works; zero-usable-dimension eval returns 502 and writes no row; active R4 response hides scores, ended R4 returns them; directive reaches Turn N+2 and a topic directive changes the persisted competency only when in-plan with remaining target turns; concurrent ended paths produce one report call/version; report created on `complete`, hard-limit answer and hard-limit heartbeat; every `AiException` on the report stores `failed` and returns 200; rubric is read by `career_profile_version_id` even after a newer profile version is published; a late stale-pending completion cannot overwrite the failed row; no-answer complete creates failed report; retry creates version 1 when ended with no row; server-computed overall and omitted-dimension unassessed; coverage partial; report retry new version, stale pending retry, 409, 404s; report hidden while open; ai_assessed level; judged level stored; learning mode stored; ledger prefixes and actual cost; consent 403; 401/antiforgery; no eval fields in transcript; `CompleteInterviewResponse` only on complete.
  - Web: ended report render (full/partial/failed/pending/no report), per-question evaluations, retry, hidden during active.

## Decisions

- Evaluation runs inline in the answer request, parallel only at the provider level; no background jobs. (default)
- Directives are stored per evaluation and apply to Turn **N+2** (one completed-turn lag). (default)
- Evaluations are upserted by `turn_id`; retries replace the row. (default)
- Reports are versioned rows; retry appends a new version and serves the latest. (default)
- The server computes `overall` from assessed rubric weights; unassessed dimensions are excluded and weights renormalised; one decimal. (default)
- Every ended path (complete, hard-limit answer, hard-limit heartbeat) generates a report; report failure never blocks Ended. (default)
- A `pending` report older than 2 minutes is retryable. (default)
- The evaluation route uses the Turn id and returns scores only after Ended. (default)
- Report retry on a no-report Interview is 404, not a create. (default)
- Baseline Interview labelling stays in the web; no new column. (default)
- Learning Mode reports but never changes Proficiency/trends; hints/Hinted Answer remain out of scope. (user, D-041)
- Rubric dimensions/weights always come from the interview snapshot. (user, D-034)

## Out of scope

- Voice/Live evaluation, Live Directives, transcript segments.
- Learning Mode hints and Hinted Answer flagging.
- Proficiency, skill evidence, Qualifying Assessments, Comparable trend, Progress & Insights (Phase 3).
- History list, report/transcript pages beyond the ended room, deletion/tombstones (piece 6).
- Coding exercises/Monaco (Phase 3).
- Changing the duration reservation formula or adding background jobs.
