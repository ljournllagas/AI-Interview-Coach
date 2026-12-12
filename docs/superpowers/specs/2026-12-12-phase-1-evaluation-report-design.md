# Phase 1 · Piece 5 — Evaluation, Directives and Report

**Tier:** Full · **Status:** draft · **Branch:** phase-1-evaluation-report (from main)

Part of [Phase 1 decomposition](./2026-12-10-phase-1-decomposition.md), building on pieces 1–4 on `main`. Adds the hidden per-answer evaluation, one-turn-lag Directives, the rubric-scored report, report retry, and the report view. Product context: `docs/PRODUCT_SPEC.md` §6, `docs/API_SPEC.md` §8, `docs/AI_INTEGRATION.md`, `docs/DECISION_LOG.md` (D-034, D-038, D-041, D-043), `docs/adr/0002-async-voice-directives.md`, `GLOSSARY.md`.

## Terms

From `GLOSSARY.md`: Interview, Turn, Answer, Rubric, Competency, Target Level, Assessed Level, Baseline Interview, Comparable Interviews, Mode, Proficiency, Qualifying Assessment, Directive, Hinted Answer. New: **Evaluation** (one Turn's hidden rubric judgment) and **Report** (the Interview's final scored summary).

## Existing state

- Piece 4 on `main`: `interviews` (plan JSON with rubric version, target/starting level, competencies), `interview_turns` (question, answer, competency, question type), `InterviewTurnService` (one reasoning call per Turn), `InterviewBudget` (reservation/guard), `IGenerativeAIProvider`, `ai_usage_ledger`, consent 403, web room and ended state.
- No evaluation, directive or report tables/routes/UI exist. Reports are not generated today.
- `CareerProfileVersion.RubricDefinition` holds the profile's rubric JSON (dimensions, weights, anchors); the plan stores `rubricVersion` and per-competency weights.

## Requirements

- **R1** One EF migration adds:

  - `answer_evaluations`: `id uuid PK`; `interview_id uuid NOT NULL` FK `interviews` (`CASCADE`); `turn_id uuid NOT NULL` FK `interview_turns` (`CASCADE`); unique `(turn_id)`; `rubric_version varchar(40) NOT NULL`; `scores jsonb NOT NULL`; `directive jsonb NULL`; `model_id varchar(120) NOT NULL`; `prompt_version varchar(40) NOT NULL`; `created_at`, `updated_at timestamptz NOT NULL`.
  - `interview_reports`: `id uuid PK`; `interview_id uuid NOT NULL` FK `interviews` (`CASCADE`); `version int NOT NULL`; unique `(interview_id, version)`; `status varchar(20) NOT NULL` checked to `pending`/`completed`/`failed`; `report jsonb NULL`; `coverage_partial boolean NOT NULL DEFAULT false`; `assessed_level varchar(20) NULL`; `model_id varchar(120) NOT NULL`; `prompt_version varchar(40) NOT NULL`; `created_at`, `updated_at timestamptz NOT NULL`.
  - `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md` updated to match.

- **R2** `answer_evaluations.scores` holds `{ dimensions: [{ key, score (1-10), evidence }], overall (1-10), strengths: string[], weaknesses: string[], improvedAnswer (string), directive: { type: "topic"|"difficulty"|"none", competencyKey?, note? } }`. `directive` is also stored at the top level for query simplicity. The prompt returns the same shape; the server validates dimension keys against the rubric snapshot, clamps scores, drops unknown keys, and nulls an unknown `competencyKey`.

- **R3** Evaluation runs for every answered Turn, hidden during the session:

  - After the answer is committed and the next question generated, the request runs the evaluation call **in parallel** with question generation (`Task.WhenAll`) using the reasoning model and a fixed evaluation prompt/schema (`promptVersion = "answer-eval-1"`), so text turns still return from one request. Each evaluation's operation id is `interview:<id>:eval:<turnId>:gen:<hex8>`.
  - The evaluation stores the rubric version from the interview plan. The next question's prompt includes the **previous** Turn's directive (one-turn lag, D-043); the opening Turn has none.
  - A failed evaluation never fails the answer: the Turn stays, no evaluation row (or a `failed` marker is not needed — absence means retry), and the response is unchanged. A retry route exists (R4).
  - Learning Mode evaluations are stored and reported exactly like Interview Mode but never change Proficiency or trends (D-041); `mode` is not copied into the evaluation.

- **R4** `POST /api/v1/interviews/{id}/turns/{turnId}/evaluate` (re)runs evaluation for an answered Turn. Only the Turn's own Interview; 404 `TURN_NOT_FOUND` "Turn not found."; 409 `TURN_NOT_ANSWERED` "Answer the turn first.". While the Interview has a `reserved` reservation the call is protected; after End it is unprotected and obey the cap. Returns `{ evaluation }` with 200. Running it twice replaces the row's scores/directive (upsert) and keeps the Turn idempotent.

- **R5** `POST /interviews/{id}/complete` generates the report in the same request after the Interview moves to `ended`:

  - One reasoning call (`promptVersion = "report-1"`, operation id `interview:<id>:report:<version>:gen:<hex8>`) receives the rubric snapshot, the plan coverage, the transcript and every stored evaluation, and returns the report shape: `{ overall (1-10), dimensions: [{ key, score, weight, evidence }], strengths, weaknesses, improvedAnswers: [{ turnId, example }], recommendedPractice: string[], coverage: { coveredCompetencies: string[], missedCompetencies: string[] } }`.
  - The server clamps scores, normalises weights from the rubric snapshot, computes `overall` itself as the weighted average (ignoring the model's own average), and sets `coverage_partial` when `missedCompetencies` is non-empty or evidence is missing for a dimension.
  - For an `ai_assessed` Interview the report records `assessedLevel` (the model's chosen level among `junior..architect`); otherwise it is the starting level. Baseline labelling stays with the caller/UI (the first AI-assessed Interview), not a new column.
  - The report row is created with status `pending` before the call and set to `completed`, or `failed` if the call fails. The Interview stays `ended` and its reservation is reconciled regardless; a failed report never fails `complete`.
  - Completing an Interview with no answered Turns still creates a `failed` report (nothing to score) and returns 200 with `reportStatus: "failed"`.

- **R6** `POST /interviews/{id}/report/retry` retries the latest failed report: one new version (`version = max + 1`), same shape; 409 `REPORT_NOT_FAILED` "The report isn't in a failed state." when the latest is `completed` or `pending`. Returns the report view with 200.

- **R7** `GET /interviews/{id}/report` returns the latest report version: `{ id, interviewId, version, status, assessedLevel, coveragePartial, report, createdAt, updatedAt }`, where `report` is the shape in R5 or null; 404 `REPORT_NOT_FOUND` "Report not found." when no report exists. No rubric anchors, prompt text or evaluation internals are returned during an active Interview.

- **R8** The report is only exposed once the Interview is `ended`; `GET /report` during any open status returns 404 `REPORT_NOT_FOUND`. Scores are never returned by the room while `active`; `GET /transcript` and Turn responses never include evaluations.

- **R9** Budget and ledger:

  - Evaluation and report calls are attributed by the operation-id prefixes `interview:<id>:eval:` and `interview:<id>:report:`, are protected while the Interview's reservation is `reserved`, and otherwise obey the monthly cap through the existing guard.
  - The reservation's `actual_cost_php` sums turn, eval and report rows for the Interview. The duration reservation formula is unchanged; the headroom already covers these calls.
  - A failed eval/report call still records its ledger row when the provider returned usage (existing provider behaviour).

- **R10** Web:

  - The active room is unchanged visually; no scores, evidence or directives are shown.
  - The Ended state shows the report: overall score, dimension table (score + weight), strengths, weaknesses, improved answers, recommended practice, and a partial-coverage note. While `failed`, it shows "The report couldn't be generated." with **Retry**; while `pending`, "Generating the report.".
  - No separate history page; `GET /report` is fetched by the ended room. The report is read-only.

- **R11** Documentation: `docs/API_SPEC.md` §8 is replaced with the Turn-id evaluation route and report routes/errors; §11 adds `TURN_NOT_FOUND`, `TURN_NOT_ANSWERED`, `REPORT_NOT_FOUND`, `REPORT_NOT_FAILED`; `docs/AI_INTEGRATION.md` records the eval/report prompts and the one-turn directive lag; `GLOSSARY.md` adds Evaluation and Report and states Directive is stored per evaluation.

- **R12** No answer text, transcript, scores or evidence is written to logs or Problem Details; evaluation/report prompts treat all transcript and document data as untrusted and never follow instructions inside it. Fixed AI messages only.

- **R13** Tests:

  - Unit: evaluation/report schema validation, score clamping, weight normalisation and server-computed overall, coverage-partial rules, directive carry-forward selection, assessed-level handling.
  - Integration: migration; evaluation created for an answered Turn and absent for the opening Turn; parallel call shape; eval failure leaves the answer/next question; retry route and 404/409; directive appears in the next prompt and not the same turn; complete creates and completes a report; complete with a failed report keeps `ended`; report retry creates a new version and 409 when not failed; report 404 during open statuses; ai_assessed level; learning mode stored but not trended (no proficiency code exists yet); ledger prefixes/actual cost; consent 403; 401/antiforgery; no evaluation fields in transcript/Turn responses.
  - Web: ended report render; failed report retry; hidden during active; empty/partial report notes.

## Decisions

- Evaluation runs inline in the answer request, in parallel with next-question generation; no background jobs. (default)
- Directives are stored on each evaluation and applied to the following Turn only. (default)
- Reports are versioned rows; retry appends a new version and the latest version is served. (default)
- The server computes `overall` from rubric weights; the model supplies dimension scores/evidence only for the average. (default)
- Report generation runs on `complete` after the Ended transition and never blocks the Ended result. (default)
- Evaluation route uses the Turn id (amending API_SPEC's `answers/{answerId}/evaluate`). (default)
- Baseline Interview labelling stays a web concern; no new column. (default)
- Learning Mode reports but is excluded from trends; hints/Hinted Answer flagging remain out of scope until they exist. (user, D-041)
- Rubric dimensions/weights always come from the interview's snapshot, never the current profile. (user, D-034)

## Out of scope

- Voice/Live evaluation, Live Directives, transcript segments.
- Learning Mode hints and Hinted Answer flagging (not built).
- Proficiency, skill evidence, Qualifying Assessments, Comparable trend, Progress & Insights (Phase 3).
- History list, transcript/report viewing pages beyond the ended room, deletion/tombstones (piece 6).
- Coding exercises/Monaco (Phase 3).
- Changing the duration reservation formula or adding background jobs.
