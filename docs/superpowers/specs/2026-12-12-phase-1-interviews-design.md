# Phase 1 · Piece 4 — Interview Setup and Text Turn Loop

**Tier:** Full · **Status:** draft · **Branch:** phase-1-interviews (from main)

Part of [Phase 1 decomposition](./2026-12-10-phase-1-decomposition.md), building on [Piece 1 — Foundation](./2026-12-10-phase-1-foundation-design.md), [Piece 2 — Career Profiles](./2026-12-12-phase-1-career-profiles-design.md) and [Piece 3 — Documents](./2026-12-12-phase-1-documents-design.md), all shipped on `main`. This piece adds the Interview entity and lifecycle, deterministic hidden-plan generation, AI budget reservation and the monthly cap, and the text turn loop. Product and domain context: `docs/PRODUCT_SPEC.md` §4–6 and §11, `docs/API_SPEC.md` §7, `docs/DATABASE_SCHEMA.md`, `docs/AI_INTEGRATION.md`, `docs/SECURITY_PRIVACY.md`, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-037, D-038, D-039, D-040, D-041, D-043) and `docs/adr/0002-async-voice-directives.md`.

## Terms

From `GLOSSARY.md`: Interview, Mode, Channel, Target Level, Assessed Level, Duration, Ready, Active, Paused, Interrupted, Expired, Ended, Abandoned, Interview Plan, Turn, Answer, Career Profile, Career Profile version, Competency, Rubric, Document Version, Document Analysis, AI Consent, Usage Ledger, Reservation.

This piece is the first to write the new lifecycle terms and the plan/turn terms into the glossary (R11).

## Requirements

### Interview creation and plan

- **R1** One EF migration adds:

  - `interviews`: `id uuid PK`; `status varchar(20) NOT NULL DEFAULT 'ready'` checked to `ready`, `active`, `paused`, `interrupted`, `expired`, `ended`, `abandoned`; `career_profile_key varchar(100) NOT NULL`; `career_profile_version_id uuid NOT NULL` FK to `career_profile_versions` (`RESTRICT`); `profile_version_number int NOT NULL`; `rubric_version varchar(40) NOT NULL`; `job_description_version_id uuid NULL` FK to `job_description_versions` (`RESTRICT`); `resume_version_id uuid NULL` FK to `resume_versions` (`RESTRICT`); `mode varchar(20) NOT NULL` checked to `interview`/`learning`; `channel varchar(20) NOT NULL` checked to `text`/`voice`; `target_level varchar(20) NOT NULL` checked to `junior`/`mid`/`senior`/`architect`/`ai_assessed`; `starting_level varchar(20) NOT NULL` checked to `junior`/`mid`/`senior`/`architect`; `target_role_title varchar(200) NOT NULL`; `duration_limit_minutes int NOT NULL` checked to `15`, `30`, `45`, `60`, `90`, `120`; `plan jsonb NOT NULL`; `active_seconds int NOT NULL DEFAULT 0` checked `>= 0`; `last_seen_at timestamptz NULL`; `last_checkpoint_at timestamptz NOT NULL`; `reservation_ledger_entry_id uuid NULL` FK to `ai_usage_ledger` (`SET NULL`); `started_at`, `ended_at`, `abandoned_at`, `expired_at` (all `timestamptz NULL`); `created_at`, `updated_at timestamptz NOT NULL`.
  - A partial unique index `ux_interviews_one_open` on a constant expression over `interviews` where `status IN ('ready', 'active', 'paused', 'interrupted')`, enforcing D-040's one-open-Interview rule in the database.
  - `interview_turns`: `id uuid PK`; `interview_id uuid NOT NULL` FK to `interviews` (`CASCADE`); `sequence int NOT NULL`; `question text NOT NULL`; `answer text NULL`; `competency_key varchar(100) NOT NULL`; `is_follow_up boolean NOT NULL DEFAULT false`; `answer_id uuid NULL`; `created_at timestamptz NOT NULL`; `answered_at timestamptz NULL`. Unique on `(interview_id, sequence)` and, where `answer_id` is not null, on `(interview_id, answer_id)`.
  - `app_settings` gains `monthly_budget_php numeric(10,2) NOT NULL DEFAULT 1000` checked between 500 and 1000 and `default_duration_minutes int NOT NULL DEFAULT 30` checked to the six allowed durations. The existing singleton row keeps its values through column defaults.
  - `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md` are updated to match.

  The migration adds only new tables, columns and indexes; it drops nothing and needs no backfill beyond the column defaults. Rolling back drops the two tables and the two `app_settings` columns; existing document and career-profile data is untouched. Reservation rows are excluded from `reservedPhp` when they no longer join an Interview (R4), so a rollback cannot leave phantom budget behind.

- **R2** `POST /api/v1/interviews` with `{ careerProfileKey, targetLevel, jobDescriptionVersionId?, resumeVersionId?, targetRoleTitle?, mode, channel, durationLimitMinutes? }` creates an Interview in `ready` and returns the detail shape (R9) with 201. Validation, in this order, each a 400 validation problem on the named key unless stated:

  - `careerProfileKey` is required ("Choose a career profile.") and must resolve to the currently published, active Career Profile version; otherwise 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.".
  - `targetLevel` is one of `junior`, `mid`, `senior`, `architect`, `ai_assessed` ("Choose a target level."); `mode` is `interview` or `learning` ("Choose interview or learning."); `channel` is `text` or `voice` ("Choose text or voice."). A `voice` value is rejected with `channel` → "Voice isn't available yet.".
  - `durationLimitMinutes` is optional and defaults to `app_settings.default_duration_minutes`; when present it is one of the six allowed values ("Choose a duration.").
  - `jobDescriptionVersionId` and `resumeVersionId` are optional; an unknown id is 404 `DOCUMENT_VERSION_NOT_FOUND` "Document version not found.". A version whose Document Analysis is not `completed` is accepted: it contributes no weighting and no analysis text to the prompt. A version of an archived document is accepted; archived documents remain usable.
  - `targetRoleTitle` is optional, trimmed, at most 200 characters ("Use at most 200 characters."); an empty value becomes null. When null it defaults to the selected Job Description version's parent Job Description `title` (the value the UI edits, user-set or analysis-filled) when set, else the version's analysed `title` when that analysis is `completed`, else the Career Profile's display name.
  - The current AI Consent version is required; otherwise 403 `CONSENT_REQUIRED` "AI consent is required." (the existing AI-operation mapping). Creation reserves budget, so no reservation is held for a session that cannot run.
  - The open-Interview sweep (R6) runs before the check; a still-open Interview returns 409 `INTERVIEW_ALREADY_ACTIVE` "Finish or abandon your open interview first.".
  - The budget reservation (R4) must fit; otherwise 409 `AI_BUDGET_LIMIT_REACHED` "The monthly AI budget doesn't have room for this interview.".

  On success, in one transaction: the selected document versions get `used_at` set (the existing copy-on-write rule, so a later edit creates a new version), the plan is generated (R3), the `ready` row is inserted, and the reservation ledger row is written. If the insert loses the `ux_interviews_one_open` race, the transaction rolls back and the request returns `INTERVIEW_ALREADY_ACTIVE`.

- **R3** The hidden plan is deterministic: no AI call at creation. `InterviewPlanner` builds it from the Career Profile version's ordered competencies (coverage weight, level expectations, scenario seeds, skills), the target level, the Duration and the selected Job Description's Document Analysis:

  - **Subset (D-039):** `activeMinutes = durationLimitMinutes - 3` (the wrap-up window), minimum 1. `slots = max(1, floor(activeMinutes / 5))`, so a short Interview covers only as many competencies as it can give roughly five minutes each. When the profile has more competencies than slots, candidates are ordered by least-recent evidence first (never answered for this Career Profile first, then the oldest `answered_at`), then by coverage weight descending, then by the profile's competency order; the first `slots` are selected. Recency counts answered Turns from this Career Profile's closed Interviews (`ended`, `abandoned`, `expired`) in both Modes; the Interview being created has no Turns yet.
  - **Weights:** start from each selected competency's `coverage_weight`; a Job Description `requiredSkills` entry whose `skillKey` maps to the competency adds `1.0`, a `niceToHaveSkills` entry adds `0.5`. Weights are normalised to sum to 1 over the subset.
  - **Minutes:** `weight × activeMinutes`, allocated by the largest-remainder method with ties broken by the profile's competency order; every selected competency gets at least 1 minute.
  - `startingLevel` is the target level, except `ai_assessed` starts at `mid` (D-038).
  - The persisted `plan` JSON is `{ profileKey, profileVersion, rubricVersion, targetLevel, startingLevel, activeMinutes, wrapUpMinutes: 3, followUpCapPerCompetency: 2, adaptationRules: { wrapUpMinutes: 3, followUpCapPerCompetency: 2 }, competencies: [{ key, displayName, weight, minutes, targetLevel: startingLevel, objective, scenarioSeeds }] }`, ordered by the profile's competency order. `objective` is the competency's level-expectation text for `startingLevel` (empty when absent); `scenarioSeeds` are the competency's seeds. The plan contains no rubric anchors or scoring dimensions.

  The same inputs and the same prior Turns always produce the same plan. The plan is never returned in full: only the coverage summary (R9).

- **R4** AI budget reservation and monthly cap use the existing `ai_usage_ledger` and rate card:

  - Configuration: `AiBudget:InputTokensPerMinute` (default 1200), `AiBudget:OutputTokensPerMinute` (default 300) and the existing `AiBudget:FxPhpPerUsd`; rates come from the reasoning model's `RateCard` entry.
  - `reservationPhp = round(durationLimitMinutes × (inputTokensPerMinute × inputRatePerMillion + outputTokensPerMinute × outputRatePerMillion) / 1,000,000 × fxPhpPerUsd, 2)`, minimum 0.01.
  - The month is the calendar month in `Asia/Manila`, measured by ledger `created_at`. `spentPhp` is the sum of `estimated_cost_php` of reconciled ledger rows in the month **excluding reservation rows** (`task_alias <> 'interview.reservation'`). `reservedPhp` is the sum of the month's reservation rows whose `reservation_status` is `reserved` **and which still join an existing Interview**; a rollback therefore cannot leave phantom budget. The reservation fits when `spentPhp + reservedPhp + reservationPhp ≤ monthly_budget_php`.
  - **One reservation row per Interview**, `operation_id = 'interview:<id>:reservation'` (fits the 160-character unique `operation_id`), `task_alias = 'interview.reservation'`, the reasoning model id, zero tokens, `reservation_status = 'reserved'`, usage metadata `{ "durationLimitMinutes": n }`. `interviews.reservation_ledger_entry_id` points at it for the Interview's whole life; pause/abandon/expiry set it to `released`, resume sets the same row back to `reserved` with `estimated_cost_php` recomputed over the **remaining** minutes (`durationLimitMinutes − ceil(active_seconds / 60)`, minimum 1), and complete sets it to `reconciled`. No second reservation row is ever inserted.
  - **Turn attribution:** every turn AI call uses a fresh unique `operation_id`: `interview:<id>:turn:<sequence>:gen:<8-char lowercase hex>` for generation and `...:fix:<8-char hex>` for the bounded correction call; the provider appends `#<attempt>`, so all of an Interview's AI rows still share the `interview:<id>:turn:` prefix. A retried generation gets a new suffix, so no row is dropped by the ledger's `operation_id` conflict rule. Complete sets the reservation row's `actual_cost_php` to the sum of `estimated_cost_php` over that Interview's reconciled turn rows (generation and correction alike) and `reconciled_at` to now. Reservation rows never contribute to `actual_cost_php` or `spentPhp`.
  - **Hard cap:** budget checks take a `protected` flag. An Interview turn call is protected only while its reservation row is `reserved`; everything else (Document Analysis, any other call) is unprotected. An unprotected call is refused when `spentPhp ≥ monthly_budget_php`, returning 409 `AI_BUDGET_LIMIT_REACHED` "The monthly AI budget is used up. Try again next month.". After each Interview turn, if that Interview's reconciled turn spend exceeds its reservation, the current turn finishes, the reservation is released and the Interview moves to `paused` (PRODUCT_SPEC §11's graceful pause), so one session cannot blow the cap. Interview creation keeps the "doesn't have room for this interview" detail.
  - `GET /api/v1/bootstrap` gains `budget: { capPhp, spentPhp, reservedPhp, remainingPhp, warning }`, where `warning` is true at or above 80% of the cap (`spentPhp + reservedPhp >= 0.8 × capPhp`).
  - `PUT /api/v1/settings` accepts `monthlyBudgetPhp` (500–1,000) and `defaultDurationMinutes` (the six allowed values) alongside `theme`; `GET /api/v1/settings` returns them. Either may be omitted to leave it unchanged.

### Lifecycle and time

- **R5** Interview statuses and transitions. Every state-changing route except `/heartbeat` returns the detail shape (R8) plus `latestTurn` (the newest Turn, or null) and `ended` (true for `ended` and `abandoned`); `/start`'s `latestTurn` is the opening Turn. `/heartbeat` returns 204.

  | From | Action | To | Notes |
  |---|---|---|---|
  | — | create (R2) | `ready` | Plan and reservation held. |
  | `ready` | `POST /start` | `active` | The opening AI call runs first; on success one transaction sets `started_at`, `last_seen_at`, `last_checkpoint_at`, status `active`, and inserts the opening Turn (R7). On failure nothing is written and the Interview stays `ready`. A start on an already-`active` Interview returns the current detail and opening Turn without a new call; when two starts race, the loser returns the winner's detail. |
  | `active` | `POST /pause` | `paused` | Releases the reservation; sets `last_seen_at` and `last_checkpoint_at`. |
  | `paused`, `interrupted` | `POST /resume` | `active` | Re-reserves over the remaining minutes; 409 `AI_BUDGET_LIMIT_REACHED` and stays paused when it doesn't fit. Sets `last_seen_at` and `last_checkpoint_at` to now so the stale check cannot immediately interrupt it. Past the window, 409 `INTERVIEW_RESUME_EXPIRED` "This interview can no longer be resumed."; the window is checked before the expiry sweep so this response is reachable. |
  | `ready`, `active`, `paused`, `interrupted`, `expired` | `POST /complete` | `ended` | Adds a final heartbeat gap when `last_seen_at` is set; sets `ended_at`, reconciles the reservation. No report yet. |
  | `ready`, `active`, `paused`, `interrupted`, `expired` | `POST /abandon` | `abandoned` | Releases the reservation, sets `abandoned_at`. Keeps answers; no report. |
  | `active` | stale heartbeat | `interrupted` | R6. |
  | `ready`, `paused`, `interrupted` | 7-day window passed | `expired` | R6; releases the reservation and sets `expired_at`. An `active` Interview first becomes `interrupted` (stale check), then expires on the same sweep. Expired is readable and can still be Ended or Abandoned. |

  The final heartbeat gap on complete is `min(now - last_seen_at, 60s)`, added to `active_seconds` without exceeding the Duration limit, and is skipped when `last_seen_at` is null.

  Any other action/status combination returns 409 `INTERVIEW_INVALID_STATE` with an action-specific detail: "Only a ready interview can start.", "Only an active interview can pause.", "Only a paused or interrupted interview can resume.", "This interview is already closed.", "This interview isn't active.", "There is no question to answer.". `GET` on an unknown id is 404 `INTERVIEW_NOT_FOUND` "Interview not found.".

  `updated_at` changes on every write to the Interview, including sweeps and Turn writes.

- **R6** Time is server-authoritative and transitions are lazy; there are no background jobs:

  - `last_checkpoint_at` is set at creation and on start, each heartbeat, pause, resume, every persisted answer, and complete/abandon.
  - **Interrupted:** an `active` Interview whose `now - last_seen_at > 2 minutes` becomes `interrupted` the next time any Interview is read, listed or created. The sweep also releases its reservation.
  - **Expired:** an Interview in `ready`, `paused` or `interrupted` whose `now - last_checkpoint_at > 7 days` becomes `expired` during the same sweep, releasing its reservation. An `active` Interview is first marked `interrupted` by the stale check, then expires on the same sweep.
  - The sweep runs before `GET /interviews`, `GET /interviews/{id}`, `POST /interviews` and before any state-changing action on the Interview, **except** `POST /resume`, which checks the 7-day window first (R5) so an expired session gets `INTERVIEW_RESUME_EXPIRED`. It only transitions this user's open Interview.
  - `POST /interviews/{id}/heartbeat` is allowed only on `active`: it adds `min(now - last_seen_at, 60s)` to `active_seconds`, sets `last_seen_at` and `last_checkpoint_at`, and returns 204. The first heartbeat after start adds `0`. Heartbeats continue while the tab is hidden (the browser may throttle them, which correctly produces Interrupted); only transcript polling stops while hidden.
  - The hard limit is enforced by the server on heartbeat and on answers: once `active_seconds >= durationLimitMinutes × 60`, the Interview moves to `ended` and reconciles the reservation.
  - Warning thresholds are presentation only: the room shows a 90-minute warning only when the Duration exceeds 90 minutes.

### Text turn loop

- **R7** The text loop has no evaluation and no Directives; those are piece 5.

  - **Opening Turn:** `/start` makes one reasoning-model call (`TaskAliases.TextReasoning`, operation id `interview:<id>:turn:1:gen:<hex>`) using the same prompt and response shape as a next question, but with no answer and no follow-up: the competency is the plan's highest-weight competency, ties by plan order, and the Turn is persisted with `is_follow_up = false`. The follow-up cap and correction call do not apply. A provider failure writes nothing and leaves the Interview `ready`.
  - **Answering:** `POST /interviews/{id}/answers` with `{ answerId, text }`, `answerId` a required UUID idempotency key ("Provide an answer id."; it is not the Turn's id, and piece 5's evaluation route will use `latestTurn.id`) and `text` trimmed to 1–20,000 characters (`text` → "Write between 1 and 20,000 characters."). A **new** answer requires an `active` Interview and fills the newest Turn with `answer = null`; when no such Turn exists it returns 409 `INTERVIEW_INVALID_STATE` "There is no question to answer.". A missing or stale AI Consent returns the provider's 403 `CONSENT_REQUIRED`.
  - **Idempotency:** `answerId` is unique per Interview. The replay lookup by `answerId` runs **before** the status check, so a replay after the Interview ended still returns `{ interview, latestTurn, ended: true }` instead of a 409. A replay makes no AI call; when the original answer was the last Turn, `latestTurn` is that Turn (question and answer), otherwise it is the newest Turn. If the previous attempt saved the answer but failed to generate the next Turn, the replay retries generation with a fresh operation-id suffix.
  - **Order:** the answer is saved and committed before the AI call, so a provider failure never loses it. On failure the endpoint returns the existing provider Problem Details (403 `CONSENT_REQUIRED`, 502 `AI_PROVIDER_ERROR`/`AI_OUTPUT_INVALID`, or 503 `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`) with no turn body; `GET /transcript` shows the saved answer, and replaying the same `answerId` retries generation.
  - **Next question:** one reasoning call (`TaskAliases.TextReasoning`, operation id `interview:<id>:turn:<sequence>:gen:<hex>`) with the plan's objectives, scenario seeds and level expectations for the covered competencies, the selected documents' analyses, the transcript so far and the new answer, treated as untrusted data inside clear delimiters, returning the structured shape `{ question, competencyKey, isFollowUp }`. `competencyKey` must be one of the plan's competencies; `isFollowUp` may not exceed the plan's `followUpCapPerCompetency` (total across the Interview, not consecutive) for that competency. On a violation the server makes one bounded correction call; if the correction also violates, the Turn is persisted as a primary question (coverage wins) rather than failing the answer.
  - **Wrap-up:** when the remaining active time is at most 3 minutes, the prompt instructs a closing question. When it is zero, the answer is persisted, no AI call is made, and the Interview ends (R6).
  - The success response is `{ interview, latestTurn, ended }` for both a new answer and a replay (R5); `latestTurn` is the newest Turn with its question and answer fields, and `ended` is true once the Interview is `ended` or `abandoned`. When the turn pushed spend past the reservation, `interview.status` is `paused` (R4). A new question is never generated for an `ended` Interview.

- **R8** Read endpoints:

  - `GET /api/v1/interviews` returns `[{ id, status, careerProfileKey, targetLevel, mode, channel, durationLimitMinutes, activeSeconds, updatedAt }]`, newest first, after the sweep.
  - `GET /api/v1/interviews/{id}` returns `{ id, status, careerProfileKey, profileVersionNumber, rubricVersion, targetLevel, startingLevel, targetRoleTitle, mode, channel, durationLimitMinutes, activeSeconds, coverage, reservationPhp, createdAt, startedAt, endedAt, abandonedAt, expiredAt, lastSeenAt }`; `coverage` is `[{ competencyKey, displayName, weight, minutes }]` only (R9). Unknown id is 404 `INTERVIEW_NOT_FOUND`.
  - `GET /api/v1/interviews/{id}/transcript` returns `[{ sequence, question, answer, competencyKey, isFollowUp, createdAt, answeredAt }]` in sequence order for any status. No rubric, plan internals or scoring instructions appear.

- **R9** The detail shape's `coverage` is the only plan information returned: competency display name, normalised weight and allocated minutes. Objectives, difficulty boundaries, adaptation rules, follow-up bookkeeping, rubric anchors and the plan JSON stay server-side.

### Web

- **R10** The web adds:

  - `/interviews/new`: setup form for Career Profile (published only), Target Level (including AI-assessed), Duration, Mode, Channel (Text only), optional Job Description version, optional Resume version, optional target role title. Submitting creates the `ready` Interview, then shows the plan-summary step with Competency rows (display name, minutes, normalised weight) and the budget, plus **Start** and **Abandon**. Voice is not offered. A budget warning appears when the bootstrap `warning` flag is set.
  - `/interviews/[id]`: state-dependent, so an open Interview always has a way forward:

    | Status | Controls |
    |---|---|
    | `ready` | Plan summary + **Start** + **Abandon**. |
    | `active` | Transcript, current question, answer textarea with a 20,000-character count and disabled submit while busy, **Pause**, **End** (confirms), heartbeat every 20 seconds and on visibility change, the 90-minute warning when the Duration exceeds 90 minutes. |
    | `paused`, `interrupted` | Transcript, **Resume**, **End**, **Abandon**. |
    | `expired`, `ended`, `abandoned` | Read-only transcript; `expired` also offers **End** and **Abandon**. |

    The room refreshes from the transcript endpoint and does not poll while the tab is hidden.
  - A resume card on Dashboard when an open (`ready`, `active`, `paused`, `interrupted`) Interview exists, linking to `/interviews/[id]`.
  - Copy: "Finish or abandon your open interview first.", "This interview can no longer be resumed.", "The monthly AI budget doesn't have room for this interview.", "Voice isn't available yet.", and the state-specific messages in R5.

### Docs, privacy and tests

- **R11** Documentation is reconciled with this piece:

  - `docs/API_SPEC.md` §3 covers the bootstrap budget summary and the two new settings fields, and marks the documented `/settings/ai-budget` routes as superseded by them; §7 carries this piece's routes, shapes and fixed messages, and marks `transcript-segments` (Phase 2), the report routes and `answers/{answerId}/evaluate` (piece 5, using the Turn id) and `DELETE` (piece 6) as later; §11 adds `INTERVIEW_NOT_FOUND` and `INTERVIEW_INVALID_STATE`.
  - `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql` **replace** the planned `interview_sessions`, `interview_plans`, `interview_questions`, `interview_answers`, `session_reports` and `ai_budget_periods` model with `interviews`, `interview_turns`, the `app_settings` fields and the ledger-based reservation/attribution described in R1 and R4. The reference `session_id` ledger link becomes the `interview:<id>:` operation-id prefix.
  - `GLOSSARY.md` documents Ready, Active, Interview Plan, Turn, Answer and Reservation (added with this spec), and its Expired entry now reads "A Ready, Paused or Interrupted Interview past its 7-day resume window".

- **R12** No answer text, transcript, document text, plan JSON or target role title is written to logs or Problem Details; AI error messages keep their fixed text (the R19 pattern from piece 3). Answers, document analyses and Job Description titles are treated as untrusted data in prompts.

- **R13** Tests:

  - Unit: plan determinism, subset selection (recency-first, weight tie-break) and weighting (profile only, JD boost, normalisation, largest-remainder minutes, minimum 1, `ai_assessed` starting level); reservation formula, remaining-minutes recompute and Manila month boundary; lifecycle transition table including stale, expiry and resume-window precedence; turn validation (competency key, total follow-up cap correction, wrap-up at 3 minutes, which Turn an answer fills).
  - Integration: creation validation and every rejection (including 403 `CONSENT_REQUIRED` and validation messages), reservation fit, reuse across pause/resume, release/reconcile and no double-counting, the hard cap blocking Document Analysis while a reserved Interview proceeds, an over-reservation turn pausing the Interview, unique ledger rows for retried and correction calls, one-open enforcement (including concurrent create), start/pause/resume/expire/complete/abandon response shapes, heartbeat time accumulation and hard end, a resume after a long pause not being immediately interrupted, resume past the window returning `INTERVIEW_RESUME_EXPIRED` rather than `INTERVIEW_INVALID_STATE`, answer idempotency replay before the status check and after end, saved-before-AI on provider failure and retry on replay, transcript shape, 401 signed out, antiforgery on every mutation, no AI call at creation.
  - Web: setup validation and plan summary, start → room, answer submit and busy state, ready review with Start/Abandon, pause/resume/abandon/end controls per status, budget warning and budget-paused state, resume card.

## Decisions

- Plan generation is deterministic from the profile snapshot; no AI call at creation. (user)
- The snapshot stores immutable version FKs plus the derived plan JSON; rubric/blueprint/competency JSON is not duplicated. (user)
- Reservation is duration-proportional from per-minute token constants and the reasoning rate card; one ledger row per Interview. (user)
- The monthly cap lives in `app_settings` (default ₱1,000, range 500–1,000), is edited in Settings, and the budget summary rides in bootstrap for the 80% warning. (user)
- Active time is server-authoritative; Interrupted and Expired are lazy transitions on read/list/create; creation sweeps first. (user)
- Turn contract: client `answerId` idempotency, one reasoning call per answer, plan-capped follow-ups, wrap-up in the last 3 minutes, hard end. (user)
- Learning Mode stores and shows the mode but provides no hints until piece 5. (user)
- Voice is rejected at creation with a validation problem; `channel` stays in the schema. (user)
- `complete` ends the Interview and reconciles the reservation; report routes ship in piece 5. (user)
- The plan summary exposes competency names, allocated minutes and normalised weight only. (user)
- Backend is split into a pure `InterviewPlanner`, `InterviewService` (creation, budget, lifecycle) and `InterviewTurnService` (answers, AI). (user)
- `ready` is a status: created, plan and reservation held, not started; it counts as the one open Interview. (default)
- One open Interview is enforced by a partial unique index on a constant expression, not only an application check. (default)
- Selected Job Description and Resume versions are marked `used_at` at creation, not at end. (default)
- Answers are persisted before the AI call; replaying the same `answerId` retries generation when no next Turn exists. (default)
- AI Consent is required at creation and on answers. (default)
- The default Duration comes from `app_settings.default_duration_minutes` (30). (default)
- The hard end is enforced on heartbeat and on answers; the 90-minute warning is UI-only. (default)
- A follow-up-cap violation gets one correction call, then persists as a primary question rather than failing the answer. (default)
- `GET /interviews` and `/transcript` ship now because the room needs them; history UI stays in piece 6. (default)
- One reservation ledger row per Interview is reused across pause/resume; `spentPhp` excludes reservation rows, so completed Interviews are never double-counted. (default)
- Short Interviews cover a weighted Competency subset (at most `activeMinutes / 5`), least-recent evidence first, then weight, then profile order. (default)
- The hard cap also blocks Document Analysis and any other non-Interview AI call; only a reserved Interview is protected. (default)
- Expired includes a Ready Interview; the glossary entry is narrowed accordingly. (default)
- The Baseline Interview is only an `ai_assessed` Interview in this piece; labelling and its 30-minute default are report work in piece 5. (default)
- `answerId` is a client idempotency key on the Turn; piece 5's evaluation route uses the Turn id, not this key. (default)
- A turn whose spend exceeds its reservation pauses the Interview after finishing the turn; the reservation is released. (default)
- Every AI call carries a unique operation-id suffix, so retries and correction calls never collide in the ledger. (default)
- `reservedPhp` counts only reservations that still join an Interview, so a rollback leaves no phantom budget. (default)

## Out of scope

- Voice and Gemini Live: live tokens, transcript segments, audio, reconnects, voice consent copy (Phase 2).
- Learning Mode hints and explanations; Hinted Answer flagging (piece 5).
- Hidden evaluation, Directives, the rubric-scored report, report retry (piece 5).
- Interview history UI, Comparable Interviews trend, transcript/report viewing pages (piece 6).
- Deleting an Interview or any data, R2 tombstones (piece 6).
- Coding exercises, Monaco and code review (Phase 3).
- Background jobs, queues, SignalR or timers; all transitions are request-driven.
- Manual proficiency changes, Discovered Skills, Progress & Insights, learning recommendations (Phase 3).
- The Baseline Interview label and its report treatment (piece 5).
- The Job Description vs Career Profile mismatch warning (PRODUCT_SPEC §7).
- No change to Document Analysis output, caching or prompts, and no change to Career Profile content; only the shared budget guard (R4) touches document analysis.
