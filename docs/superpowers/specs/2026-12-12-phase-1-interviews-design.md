# Phase 1 · Piece 4 — Interview Setup and Text Turn Loop

**Tier:** Full · **Status:** reviewed (6/10, round 3/3, last fixes unreviewed) · **Branch:** phase-1-interviews (from main)

Part of [Phase 1 decomposition](./2026-12-10-phase-1-decomposition.md), building on [Piece 1 — Foundation](./2026-12-10-phase-1-foundation-design.md), [Piece 2 — Career Profiles](./2026-12-12-phase-1-career-profiles-design.md) and [Piece 3 — Documents](./2026-12-12-phase-1-documents-design.md), all shipped on `main`. This piece adds the Interview entity and lifecycle, deterministic hidden-plan generation, AI budget reservation and the monthly cap, and the text turn loop. Product and domain context: `docs/PRODUCT_SPEC.md` §4–6 and §11, `docs/API_SPEC.md` §7, `docs/DATABASE_SCHEMA.md`, `docs/AI_INTEGRATION.md`, `docs/SECURITY_PRIVACY.md`, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-037, D-038, D-039, D-040, D-041, D-043) and `docs/adr/0002-async-voice-directives.md`.

## Terms

From `GLOSSARY.md`: Interview, Mode, Channel, Target Level, Assessed Level, Duration, Ready, Active, Paused, Interrupted, Expired, Ended, Abandoned, Interview Plan, Turn, Answer, Career Profile, Career Profile version, Competency, Rubric, Document Version, Document Analysis, AI Consent, Usage Ledger, Reservation.

This piece is the first to write the new lifecycle terms and the plan/turn terms into the glossary (R11).

## Existing state

Pieces 1–3 are shipped on `main`:

- Auth, AI Consent (403 `CONSENT_REQUIRED` from `ProblemMapping`), Settings (`{ theme, aiConsent }`, `PUT` requires `theme` today), Developer Profile, and bootstrap `{ appVersion, profileComplete, aiConsentState, consentVersion, csrfToken }`.
- Career Profiles: immutable published versions with competencies (`coverage_weight`, `level_expectations`, `scenario_seeds`), question blueprint and rubric version; read-only API. `career_competencies.competency_key` is `varchar(120)`.
- Documents: JD/resume versions, Document Analysis, copy-on-write `used_at` when an Interview uses a version, and list payloads that expose `latestVersionNumber` but not a version id.
- AI: `IGenerativeAIProvider.GenerateStructuredAsync(StructuredRequest{OperationId, TaskAlias, ...})`; `GeminiProvider` appends `#<attempt>` to the operation id, and `UsageLedger` inserts with `ON CONFLICT (operation_id) DO NOTHING`. `ai_usage_ledger.operation_id` is unique and `varchar(160)`.
- No Interview tables, services, endpoints or web pages exist. `docs/database/schema.sql` still carries the unused planned interview model that R11 replaces. There are no background jobs; the API runs max 1 instance.

## Requirements

### Interview creation and plan

- **R1** One EF migration adds:

  - `interviews`: `id uuid PK`; `status varchar(20) NOT NULL DEFAULT 'ready'` checked to `ready`, `active`, `paused`, `interrupted`, `expired`, `ended`, `abandoned`; `career_profile_key varchar(100) NOT NULL`; `career_profile_version_id uuid NOT NULL` FK to `career_profile_versions` (`RESTRICT`); `profile_version_number int NOT NULL`; `rubric_version varchar(40) NOT NULL`; `job_description_version_id uuid NULL` FK to `job_description_versions` (`RESTRICT`); `resume_version_id uuid NULL` FK to `resume_versions` (`RESTRICT`); `mode varchar(20) NOT NULL` checked to `interview`/`learning`; `channel varchar(20) NOT NULL` checked to `text`/`voice`; `target_level varchar(20) NOT NULL` checked to `junior`/`mid`/`senior`/`architect`/`ai_assessed`; `starting_level varchar(20) NOT NULL` checked to `junior`/`mid`/`senior`/`architect`; `target_role_title varchar(200) NOT NULL`; `duration_limit_minutes int NOT NULL` checked to `15`, `30`, `45`, `60`, `90`, `120`; `plan jsonb NOT NULL`; `active_seconds int NOT NULL DEFAULT 0` checked `>= 0`; `last_seen_at timestamptz NULL`; `last_checkpoint_at timestamptz NOT NULL`; `reservation_ledger_entry_id uuid NULL` FK to `ai_usage_ledger` (`SET NULL`); `started_at`, `ended_at`, `abandoned_at`, `expired_at` (all `timestamptz NULL`); `created_at`, `updated_at timestamptz NOT NULL`.
  - A partial unique index `ux_interviews_one_open` on a constant expression over `interviews` where `status IN ('ready', 'active', 'paused', 'interrupted')`, enforcing D-040's one-open-Interview rule in the database.
  - `interview_turns`: `id uuid PK`; `interview_id uuid NOT NULL` FK to `interviews` (`CASCADE`); `sequence int NOT NULL`; `question text NOT NULL`; `answer text NULL`; `competency_key varchar(120) NOT NULL`; `is_follow_up boolean NOT NULL DEFAULT false`; `answer_id uuid NULL` (the client `answerId` idempotency key, not a foreign key); `created_at timestamptz NOT NULL`; `answered_at timestamptz NULL`. Unique on `(interview_id, sequence)` and, where `answer_id` is not null, on `(interview_id, answer_id)`.
  - `app_settings` gains `monthly_budget_php numeric(10,2) NOT NULL DEFAULT 1000` checked between 500 and 1000 and `default_duration_minutes int NOT NULL DEFAULT 30` checked to the six allowed durations. The existing singleton row keeps its values through column defaults.
  - `docs/database/schema.sql` and `docs/DATABASE_SCHEMA.md` are updated to match.

  The migration adds only new tables, columns and indexes; it drops nothing and needs no backfill beyond the column defaults. Rolling back drops the two tables and the two `app_settings` columns; existing document and career-profile data is untouched. Reservation rows are excluded from `reservedPhp` when they no longer join an Interview (R4), so a rollback cannot leave phantom budget behind.

- **R2** `POST /api/v1/interviews` with `{ careerProfileKey, targetLevel, jobDescriptionVersionId?, resumeVersionId?, targetRoleTitle?, mode, channel, durationLimitMinutes? }` creates an Interview in `ready` and returns the detail shape (R8) plus `latestTurn: null` and `ended: false` with 201. Validation, in this order, each a 400 validation problem on the named key unless stated:

  - `careerProfileKey` is required ("Choose a career profile.") and must resolve to the currently published, active Career Profile version; otherwise 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.".
  - `targetLevel` is one of `junior`, `mid`, `senior`, `architect`, `ai_assessed` ("Choose a target level."); `mode` is `interview` or `learning` ("Choose interview or learning."); `channel` is `text` or `voice` ("Choose text or voice."). A `voice` value is rejected with `channel` → "Voice isn't available yet.".
  - `durationLimitMinutes` is optional and defaults to `app_settings.default_duration_minutes`; when present it is one of the six allowed values ("Choose a duration.").
  - `jobDescriptionVersionId` and `resumeVersionId` are optional; an unknown id, or a known id of the wrong kind (a resume id sent as `jobDescriptionVersionId`), is 404 `DOCUMENT_VERSION_NOT_FOUND` "Document version not found.". A version whose Document Analysis is not `completed` is accepted: it contributes no weighting and no analysis text to the prompt. A version of an archived document is accepted; archived documents remain usable.
  - `targetRoleTitle` is optional, trimmed, at most 200 characters ("Use at most 200 characters."); an empty value becomes null. When null it defaults to the selected Job Description version's parent Job Description `title` (the value the UI edits, user-set or analysis-filled) when set, else the version's analysed `title` when that analysis is `completed`, else the Career Profile's display name.
  - The current AI Consent version is required; otherwise 403 `CONSENT_REQUIRED` "AI consent is required." (the existing AI-operation mapping). Creation reserves budget, so no reservation is held for an interview that cannot run.
  - The open-Interview sweep (R6) runs before the check; a still-open Interview returns 409 `INTERVIEW_ALREADY_ACTIVE` "Finish or abandon your open interview first.".
  - The budget reservation (R4) must fit; otherwise 409 `AI_BUDGET_LIMIT_REACHED` "The monthly AI budget doesn't have room for this interview.".

  On success, in one transaction: the selected document versions get `used_at` set (the existing copy-on-write rule, so a later edit creates a new version), the plan is generated (R3), the `ready` row is inserted, and the reservation ledger row is written. If the insert loses the `ux_interviews_one_open` race, the transaction rolls back and the request returns `INTERVIEW_ALREADY_ACTIVE`.

- **R3** The hidden plan is deterministic: no AI call at creation. `InterviewPlanner` builds it from the Career Profile version's ordered competencies (coverage weight, level expectations, scenario seeds, skills), the target level, the Duration and the selected Job Description's Document Analysis:

  - **Subset (D-039):** `activeMinutes = durationLimitMinutes - 3` (the wrap-up window), minimum 1. `slots = max(1, floor(activeMinutes / 5))`, so a short Interview covers only as many competencies as it can give roughly five minutes each. When the profile has more competencies than slots, candidates keep the `slots` with the **oldest latest evidence**: order by each competency's most recent `answered_at` ascending (never answered first), then by coverage weight descending, then by profile order. Recency counts answered Turns from this Career Profile's closed Interviews (`ended`, `abandoned`, `expired`) in both Modes; the Interview being created has no Turns yet.
  - **Weights:** start from each selected competency's `coverage_weight`; each mapped Job Description `requiredSkills` entry multiplies it by `1.25` and each mapped `niceToHaveSkills` entry by `1.10`, counting at most two of each kind (maximum multiplier 1.7×). Weights are then normalised to sum to 1 over the subset, so one competency cannot take the whole Interview.
  - **Minutes:** give every selected competency 1 minute, then distribute the remaining minutes by the largest-remainder method over the normalised weights, ties by profile order, so the minutes sum to `activeMinutes`.
  - **Turn budget:** each competency gets `targetTurns = max(1, round(minutes / 3))`.
  - `startingLevel` is the target level, except `ai_assessed` starts at `mid` (D-038).
  - The persisted `plan` JSON is `{ profileKey, profileVersion: <number>, rubricVersion, targetLevel, startingLevel, activeMinutes, wrapUpMinutes: 3, followUpCapPerCompetency: 2, adaptationRules: { wrapUpMinutes: 3, followUpCapPerCompetency: 2 }, competencies: [{ key, displayName, weight, minutes, targetTurns, targetLevel: startingLevel, objective, scenarioSeeds }] }`, ordered by the profile's competency order. `objective` is the competency's level-expectation text for `startingLevel` (empty when absent); `scenarioSeeds` are the competency's seeds. The plan contains no rubric anchors or scoring dimensions.
  - **Scheduling:** the next primary Turn targets the competency with the largest `targetTurns - answeredTurns` (Turns persisted for that competency); ties by weight descending, then plan order. Once every target is met, it targets the highest-weight competency with the fewest answered Turns. A follow-up stays on the current competency while that competency's follow-ups are below the cap.

  The same inputs and the same prior Turns always produce the same plan. The plan is never returned in full: only the coverage summary (R9).

- **R4** AI budget reservation and monthly cap use the existing `ai_usage_ledger` and rate card:

  - Configuration: `AiBudget:InputTokensPerMinute` (default 1200), `AiBudget:OutputTokensPerMinute` (default 300) and the existing `AiBudget:FxPhpPerUsd`; rates come from the reasoning model's `RateCard` entry.
  - `reservationPhp = round(durationLimitMinutes × (inputTokensPerMinute × inputRatePerMillion + outputTokensPerMinute × outputRatePerMillion) / 1,000,000 × fxPhpPerUsd, 2)`, minimum 0.01.
  - The month is the calendar month in `Asia/Manila`, measured by ledger `created_at`. `spentPhp` is the sum of `estimated_cost_php` of reconciled ledger rows in the month **excluding reservation rows** (`task_alias <> 'interview.reservation'`). `reservedPhp` is the sum of all outstanding reservation rows whose `reservation_status` is `reserved` **and which still join an existing Interview**, regardless of the row's month, because a reservation created last month but still held this month must keep blocking budget. A rollback therefore cannot leave phantom budget. The reservation fits when `spentPhp + reservedPhp + reservationPhp ≤ monthly_budget_php`.
  - **One reservation row per Interview**, `operation_id = 'interview:<id>:reservation'` (fits the 160-character unique `operation_id`), `task_alias = 'interview.reservation'`, the reasoning model id, zero tokens, `reservation_status = 'reserved'`, usage metadata `{ "durationLimitMinutes": n }`. `interviews.reservation_ledger_entry_id` points at it for the Interview's whole life; pause/abandon/expiry set it to `released`, resume sets the same row back to `reserved` with `estimated_cost_php` recomputed over the **remaining** minutes (`durationLimitMinutes − ceil(active_seconds / 60)`, minimum 1), and complete sets it to `reconciled`. No second reservation row is ever inserted.
  - **Turn attribution:** every turn AI call uses a fresh unique `operation_id`: `interview:<id>:turn:<sequence>:gen:<8-char lowercase hex>` for generation and `...:fix:<8-char hex>` for the bounded correction call; the provider appends `#<attempt>`, so all of an Interview's AI rows still share the `interview:<id>:turn:` prefix. A retried generation gets a new suffix, so no row is dropped by the ledger's `operation_id` conflict rule. Complete sets the reservation row's `actual_cost_php` to the sum of `estimated_cost_php` over that Interview's reconciled turn rows (generation and correction alike) and `reconciled_at` to now. Reservation rows never contribute to `actual_cost_php` or `spentPhp`.
  - **Hard cap:** budget checks take a `protected` flag. An Interview turn call is protected only while its reservation row is `reserved`; everything else (Document Analysis, any other call) is unprotected. An unprotected call is refused when `spentPhp ≥ monthly_budget_php`, returning 409 `AI_BUDGET_LIMIT_REACHED` "The monthly AI budget is used up. Try again next month.". After each Interview turn, if that Interview's reconciled turn spend exceeds its reservation, the current turn finishes, the reservation is released and the Interview moves to `paused` (PRODUCT_SPEC §11's graceful pause), so one Interview cannot blow the cap. Interview creation keeps the "doesn't have room for this interview" detail.
  - `GET /api/v1/bootstrap` gains `budget: { capPhp, spentPhp, reservedPhp, remainingPhp, warning }`, where `remainingPhp = max(0, capPhp - spentPhp - reservedPhp)` and `warning` is true at or above 80% of the cap (`spentPhp + reservedPhp >= 0.8 × capPhp`).
  - `PUT /api/v1/settings` accepts `monthlyBudgetPhp` (500–1,000) and `defaultDurationMinutes` (the six allowed values) alongside `theme`; every field is optional and an omitted field is unchanged, so the existing theme-only client keeps working and `{}` is a no-op. Validation messages: `monthlyBudgetPhp` → "Choose a budget between 500 and 1,000.", `defaultDurationMinutes` → "Choose a duration.". `GET /api/v1/settings` returns `{ theme, monthlyBudgetPhp, defaultDurationMinutes, aiConsent }`, preserving the existing `aiConsent` object the Privacy section renders; voice preference stays absent until Phase 2.

### Lifecycle and time

- **R5** Interview statuses and transitions. Every state-changing route except `/heartbeat` returns the detail shape (R8) plus `latestTurn` (the newest Turn, or null) and `ended` (true for `ended` and `abandoned`); creation returns 201 and other state-changing successes return 200. `/start`'s `latestTurn` is the opening Turn. `/heartbeat` returns 204 unless it reaches the hard limit, in which case it ends the Interview and returns the same 200 body.

  | From | Action | To | Notes |
  |---|---|---|---|
  | — | create (R2) | `ready` | Plan and reservation held. |
  | `ready` | `POST /start` | `active` | The opening AI call runs first; on success one transaction sets `started_at`, `last_seen_at`, `last_checkpoint_at`, status `active`, and inserts the opening Turn (R7). On failure nothing is written and the Interview stays `ready`. A start on an already-`active` Interview returns the current detail and opening Turn without a new call; when two starts race, the loser returns the winner's detail. |
  | `active` | `POST /pause` | `paused` | Releases the reservation; sets `last_seen_at` and `last_checkpoint_at`. Also the over-reservation outcome of R4, which sets no extra timestamp. |
  | `active` | Duration limit or heartbeat limit | `ended` | R6; sets `ended_at`, reconciles the reservation. |
  | `paused`, `interrupted` | `POST /resume` | `active` | Re-reserves over the remaining minutes; 409 `AI_BUDGET_LIMIT_REACHED` and stays paused when it doesn't fit. Sets `last_seen_at` and `last_checkpoint_at` to now so the stale check cannot immediately interrupt it. Past the window, 409 `INTERVIEW_RESUME_EXPIRED` "This interview can no longer be resumed."; the window is checked before the expiry sweep so this response is reachable. |
  | `ready`, `active`, `paused`, `interrupted`, `expired` | `POST /complete` | `ended` | Adds a final heartbeat gap when `last_seen_at` is set; sets `ended_at`, reconciles the reservation. No report yet. |
  | `ready`, `active`, `paused`, `interrupted`, `expired` | `POST /abandon` | `abandoned` | Releases the reservation, sets `abandoned_at`. Keeps answers; no report. |
  | `active` | stale heartbeat | `interrupted` | R6. |
  | `ready`, `paused`, `interrupted` | 7-day window passed | `expired` | R6; releases the reservation and sets `expired_at`. An `active` Interview first becomes `interrupted` (stale check), then expires on the same sweep. Expired is readable and can still be Ended or Abandoned. |

  The final heartbeat gap on complete applies only when the Interview is `active`: it is `min(now - last_seen_at, 60s)`, added to `active_seconds` without exceeding the Duration limit. Completing a `ready`, `paused`, `interrupted` or `expired` Interview adds no gap.

  Any other action/status combination returns 409 `INTERVIEW_INVALID_STATE` with an action-specific detail: "Only a ready interview can start.", "Only an active interview can pause.", "Only a paused or interrupted interview can resume.", "This interview is already closed.", "This interview isn't active.", "There is no question to answer.". `GET` on an unknown id is 404 `INTERVIEW_NOT_FOUND` "Interview not found.".

  `updated_at` changes on every write to the Interview, including sweeps and Turn writes.

- **R6** Time is server-authoritative and transitions are lazy; there are no background jobs:

  - `last_checkpoint_at` is set at creation and on start, each heartbeat, pause, resume, every persisted answer, and complete/abandon.
  - **Interrupted:** an `active` Interview whose `now - last_seen_at > 2 minutes` becomes `interrupted` the next time any Interview is read, listed or created. The sweep also releases its reservation.
  - **Expired:** an Interview in `ready`, `paused` or `interrupted` whose `now - last_checkpoint_at > 7 days` becomes `expired` during the same sweep, releasing its reservation. An `active` Interview is first marked `interrupted` by the stale check, then expires on the same sweep.
  - The sweep runs before `GET /interviews`, `GET /interviews/{id}`, `POST /interviews` and before any state-changing action on the Interview, **except** `POST /resume`, which checks the 7-day window first (R5) so an expired Interview gets `INTERVIEW_RESUME_EXPIRED`. It only transitions this user's open Interview.
  - `POST /interviews/{id}/heartbeat` is allowed only on `active`: it adds `min(now - last_seen_at, 60s)` to `active_seconds`, sets `last_seen_at` and `last_checkpoint_at`, and returns 204. When the accumulated time reaches the Duration limit it ends the Interview (R5) and returns the 200 `{ interview, latestTurn, ended: true }` body instead. Heartbeats continue while the tab is hidden (the browser may throttle them, which correctly produces Interrupted); only transcript polling stops while hidden.
  - The hard limit is enforced by the server on heartbeat and on answers: once `active_seconds >= durationLimitMinutes × 60`, the Interview moves to `ended` and reconciles the reservation.
  - Warning thresholds are presentation only: the room shows a 90-minute warning only when the Duration exceeds 90 minutes.

### Text turn loop

- **R7** The text loop has no evaluation and no Directives; those are piece 5.

  - **Opening Turn:** `/start` makes one reasoning-model call (`TaskAliases.TextReasoning`, operation id `interview:<id>:turn:1:gen:<hex>`) using the same prompt and response shape as a next question, but with no answer and no follow-up: the competency is the plan's highest-weight competency, ties by plan order, and the Turn is persisted with `is_follow_up = false`. The follow-up cap and correction call do not apply. A provider failure returns its Problem Details (403/502/503) and writes nothing, leaving the Interview `ready`.
  - **Answering:** `POST /interviews/{id}/answers` with `{ answerId, text }`, `answerId` a required UUID idempotency key ("Provide an answer id."; it is not the Turn's id, and piece 5's evaluation route will use `latestTurn.id`) and `text` trimmed to 1–20,000 characters (`text` → "Write between 1 and 20,000 characters."). A **new** answer requires an `active` Interview and fills the newest Turn with `answer = null`. The write is conditional on the Interview still being `active`, the Turn still unanswered and the Turn still being the newest: the answer update and the following Turn insert both re-check those conditions inside their transactions, so two answers with different `answerId`s cannot overwrite one Turn and a concurrent pause/complete/abandon cannot leave a question on a closed Interview. A failed condition returns 409 `INTERVIEW_INVALID_STATE` "There is no question to answer.". A missing or stale AI Consent returns the provider's 403 `CONSENT_REQUIRED`.
  - **Idempotency:** `answerId` is unique per Interview. The replay lookup by `answerId` runs **before** the status check, so a replay after the Interview ended still returns `{ interview, latestTurn, ended: true }` instead of a 409; replays never make an AI call except the retry below. If the previous attempt saved the answer but failed to generate the next Turn, the replay retries generation **only when the Interview is still `active`, its reservation row is still `reserved`, and no later Turn exists**; otherwise it returns the current `{ interview, latestTurn, ended }` with no call. A retry uses a fresh operation-id suffix.
  - **Order:** the answer is saved and committed before the AI call, so a provider failure never loses it. On failure the endpoint returns the existing provider Problem Details (403 `CONSENT_REQUIRED`, 502 `AI_PROVIDER_ERROR`/`AI_OUTPUT_INVALID`, or 503 `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`) with no turn body; `GET /transcript` shows the saved answer, and replaying the same `answerId` retries generation.
  - **Next question:** the server first chooses the competency by R3's scheduling rule and passes it to one reasoning call (`TaskAliases.TextReasoning`, operation id `interview:<id>:turn:<sequence>:gen:<hex>`) with the plan's weights, allocated minutes, `targetTurns` and answered turns (the remaining coverage), the requested competency's objective and scenario seeds, the selected documents' analyses, the transcript so far and the new answer — all treated as untrusted data inside clear delimiters. The model returns `{ question, isFollowUp }`; the server assigns the requested `competencyKey`. A follow-up stays on the current competency while its total follow-ups are below `followUpCapPerCompetency` (total across the Interview, not consecutive). If the model marks a follow-up beyond the cap, the server makes one bounded correction call (`interview:<id>:turn:<sequence>:fix:<hex>`); if the correction still violates, the Turn is persisted as a primary question on the requested competency rather than failing the answer. Two concurrent retries of the same `answerId` may both call the model, but the unique `(interview_id, sequence)` insert lets only one persist; the loser discards its generated Turn and returns the winner's current state.
  - **Wrap-up:** when the remaining active time is at most 3 minutes, the prompt instructs a closing question. When it is zero, the answer is persisted, no AI call is made, and the Interview ends (R6).
  - The success response is `{ interview, latestTurn, ended }` for both a new answer and a replay (R5); `latestTurn` is the newest Turn in the transcript-item shape (R8), and `ended` is true once the Interview is `ended` or `abandoned`. When the turn pushed spend past the reservation, `interview.status` is `paused` (R4). A new question is never generated for an Interview that is no longer `active`.

- **R8** Read endpoints:

  - `GET /api/v1/interviews` returns `[{ id, status, careerProfileKey, targetLevel, mode, channel, durationLimitMinutes, activeSeconds, updatedAt }]`, newest first by `createdAt`, after the sweep.
  - `GET /api/v1/interviews/{id}` returns `{ id, status, careerProfileKey, profileVersionNumber, rubricVersion, targetLevel, startingLevel, targetRoleTitle, mode, channel, durationLimitMinutes, activeSeconds, coverage, reservationPhp, createdAt, startedAt, endedAt, abandonedAt, expiredAt, lastSeenAt }`; `coverage` is `[{ competencyKey, displayName, weight, minutes }]` only (R9). `reservationPhp` is the currently held reservation amount: the row's estimate while `reserved`, and `0` once the row is `released` or `reconciled`. Unknown id is 404 `INTERVIEW_NOT_FOUND`.
  - `GET /api/v1/interviews/{id}/transcript` returns `{ interview: <detail shape>, turns: [{ id, sequence, question, answer, competencyKey, isFollowUp, createdAt, answeredAt }] }`, turns in sequence order for any status, so the room learns about server-side status changes without a second read. No rubric, plan internals or scoring instructions appear.

- **R9** The detail shape's `coverage` is the only plan information returned: competency display name, normalised weight and allocated minutes. Objectives, difficulty boundaries, adaptation rules, follow-up bookkeeping, rubric anchors and the plan JSON stay server-side.

### Web

- **R10** The web adds:

  - `/interviews/new`: setup form for Career Profile (published only), Target Level (including AI-assessed), Duration, Mode, Channel (Text only), optional Job Description or Resume (the document list; the selected document's latest version id is resolved through `GET /api/v1/job-descriptions/{id}` or `/resumes/{id}`), and optional target role title. Submitting creates the `ready` Interview and navigates to `/interviews/[id]`, whose `ready` state shows the plan summary and the budget with **Start** and **Abandon** — a refresh never strands the user on the form with an open Interview. Voice is not offered. A budget warning appears when the bootstrap `warning` flag is set.
  - Entry point: a "New interview" sidebar item (the app-shell test list changes) and a Dashboard call to action when no Interview is open.
  - `/interviews/[id]`: state-dependent, so an open Interview always has a way forward:

    | Status | Controls |
    |---|---|
    | `ready` | Plan summary with Competency rows (display name, minutes, normalised weight), budget, **Start** and **Abandon**. |
    | `active` | Transcript, current question, answer textarea with a 20,000-character count and disabled submit while busy, **Pause**, **End** (confirms), heartbeat every 20 seconds and on visibility change, the 90-minute warning when the Duration exceeds 90 minutes. |
    | `paused`, `interrupted` | Transcript, **Resume**, **End**, **Abandon**. |
    | `expired`, `ended`, `abandoned` | Read-only transcript; `expired` also offers **End** and **Abandon**. |

    On a provider failure the answer stays in the textarea and the room keeps its `answerId`, shows the fixed Problem Details message, and offers **Retry**, which re-posts the same `answerId`; the transcript reloads so the saved answer is visible without a lost question.
    The room refreshes from the transcript endpoint (whose body carries the Interview, so a sweep or hard end changes the controls) and applies the 200 heartbeat body when the hard limit ends the Interview. It does not poll while the tab is hidden.
  - Settings gains **Monthly AI budget** (₱500–1,000) and **Default interview duration** (the six options) controls that save through `PUT /settings` and refresh the bootstrap budget summary.
  - A resume card on Dashboard when an open (`ready`, `active`, `paused`, `interrupted`) Interview exists, linking to `/interviews/[id]`.
  - Copy: "Finish or abandon your open interview first.", "This interview can no longer be resumed.", "The monthly AI budget doesn't have room for this interview.", "Voice isn't available yet.", and the state-specific messages in R5.

### Docs, privacy and tests

- **R11** Documentation is reconciled with this piece:

  - `docs/API_SPEC.md` §3 covers the bootstrap budget summary and the two new settings fields (the `aiConsent` object stays in the settings response), and marks the documented `/settings/ai-budget` routes as superseded by them; §7 carries this piece's routes, shapes and fixed messages, notes that the answer body `answerId` is the idempotency key in place of the generic `Idempotency-Key` header for this route, and marks `transcript-segments` (Phase 2), the report routes and `answers/{answerId}/evaluate` (piece 5, using the Turn id) and `DELETE` (piece 6) as later; §11 adds `INTERVIEW_NOT_FOUND` and `INTERVIEW_INVALID_STATE`. A retried `POST /interviews` after a lost response returns 409 `INTERVIEW_ALREADY_ACTIVE`; a retried `/complete` or `/abandon` after success returns 409 `INTERVIEW_INVALID_STATE` "This interview is already closed."; the client treats both as success and loads the open/closed Interview (the Dashboard resume card exposes it), which is also the recovery path for a lost response.
  - `docs/AI_INTEGRATION.md` §4/§7 are reconciled: the Interview snapshot is immutable version FKs plus the derived plan JSON, not a duplicated profile/rubric snapshot, because the referenced versions never change.
  - `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql` **replace** the planned `interview_sessions`, `interview_plans`, `interview_questions`, `interview_answers`, `session_reports` and `ai_budget_periods` model with `interviews`, `interview_turns`, the `app_settings` fields and the ledger-based reservation/attribution described in R1 and R4. The planned `app_settings.ai_budget_limit_php` and `default_interview_duration_minutes` columns, and the `ai_budget_periods` table and index, are removed from the reference schema; the new columns are `monthly_budget_php` and `default_duration_minutes`. The reference `session_id` ledger link becomes the `interview:<id>:` operation-id prefix.
  - `GLOSSARY.md` documents Ready, Active, Interview Plan, Turn, Answer and Reservation (added with this spec), and its Expired entry now reads "A Ready, Paused or Interrupted Interview past its 7-day resume window".

- **R12** No answer text, transcript, document text, plan JSON or target role title is written to logs or Problem Details; AI error messages keep their fixed text (the R19 pattern from piece 3). Answers, document analyses and Job Description titles are treated as untrusted data in prompts.

- **R13** Tests:

  - Unit: plan determinism, subset selection (oldest latest evidence, weight tie-break), multiplicative JD boost and its cap, minutes summing to `activeMinutes`, `targetTurns` and the scheduling rule; reservation formula, remaining-minutes recompute and Manila month boundary; lifecycle transition table including stale, expiry and resume-window precedence; turn validation (follow-up cap correction, wrap-up at 3 minutes, which Turn an answer fills).
  - Integration: creation validation and every rejection (including 403 `CONSENT_REQUIRED` and validation messages), creation body with `latestTurn: null`, reservation fit, reuse across pause/resume, release/reconcile and no double-counting, cross-month reservations still counted, the hard cap blocking Document Analysis while a reserved Interview proceeds, an over-reservation turn pausing the Interview, unique ledger rows for retried and correction calls, one-open enforcement (including concurrent create), start/pause/resume/expire/complete/abandon response shapes, a failed start leaving the Interview `ready`, heartbeat 204 normally and 200 when it ends at the limit, a resume after a long pause not being immediately interrupted, resume past the window returning `INTERVIEW_RESUME_EXPIRED` rather than `INTERVIEW_INVALID_STATE`, settings GET preserving `aiConsent` and accepting partial updates, transcript returning the Interview and turns with ids, answer idempotency replay before the status check and after end, no generation on replay when paused/interrupted/expired or unreserved, two concurrent answers not overwriting one Turn and two retries persisting one next Turn, saved-before-AI on provider failure and retry on replay, scheduled competency coverage, 401 signed out, antiforgery on every mutation, no AI call at creation.
  - Web: setup validation, latest-version document selection and plan summary, start → room, answer submit and busy state, provider-failure state that keeps the answer and retries the same `answerId`, status changes arriving from the transcript body and a 200 heartbeat, ready review with Start/Abandon (including after refresh), pause/resume/abandon/end controls per status, budget warning and budget-paused state, Settings budget/default-duration controls with the Privacy card still rendering, entry point and resume card.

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
- `reservedPhp` counts only reservations that still join an Interview, so a rollback leaves no phantom budget; outstanding reservations count across months, while spend is month-scoped. (default)
- The answer write and next-Turn insert are conditional on the Interview still being active and the Turn still unanswered and newest; a lost condition returns `INTERVIEW_INVALID_STATE`. (default)
- `latestTurn` and transcript items carry the Turn id, which piece 5's evaluation route uses. (default)
- The server chooses each primary question's Competency by the plan's scheduling rule; the model writes the question and only proposes a follow-up. (default)
- The transcript response carries the Interview so the room sees server-side status changes. (default)
- The JD boost is multiplicative with a 1.7× cap, so one Job Description skill cannot collapse the plan to one Competency. (default)
- The settings response keeps the existing `aiConsent` object; its PUT treats every field as optional. (default)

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
