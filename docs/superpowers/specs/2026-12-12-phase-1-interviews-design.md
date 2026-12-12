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

  The migration adds only new tables, columns and indexes; it drops nothing and needs no backfill beyond the column defaults. Rolling back drops the two tables and the two `app_settings` columns; no data outside them is affected.

- **R2** `POST /api/v1/interviews` with `{ careerProfileKey, targetLevel, jobDescriptionVersionId?, resumeVersionId?, targetRoleTitle?, mode, channel, durationLimitMinutes? }` creates an Interview in `ready` and returns the detail shape (R9) with 201. Validation, in this order, each a validation problem on the named key unless stated:

  - `careerProfileKey` is required and must resolve to the currently published, active Career Profile version; otherwise 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.".
  - `targetLevel` is one of `junior`, `mid`, `senior`, `architect`, `ai_assessed`; `mode` is `interview` or `learning`; `channel` is `text` or `voice`. A `voice` value is rejected with `channel` → "Voice isn't available yet.".
  - `durationLimitMinutes` is optional and defaults to `app_settings.default_duration_minutes`; when present it is one of the six allowed values.
  - `jobDescriptionVersionId` and `resumeVersionId` are optional; an unknown id is 404 `DOCUMENT_VERSION_NOT_FOUND` "Document version not found.".
  - `targetRoleTitle` is optional, trimmed, at most 200 characters; an empty value becomes null. When null it defaults to the selected Job Description version's analysed `title`, else the Career Profile's display name.
  - The current AI Consent version is required; otherwise 409 `CONSENT_REQUIRED` (the existing code and detail used by AI operations). Creation reserves budget, so no reservation is held for a session that cannot run.
  - The open-Interview sweep (R6) runs before the check; a still-open Interview returns 409 `INTERVIEW_ALREADY_ACTIVE` "Finish or abandon your open interview first.".
  - The budget reservation (R4) must fit; otherwise 409 `AI_BUDGET_LIMIT_REACHED` "The monthly AI budget doesn't have room for this interview.".

  On success, in one transaction: the selected document versions get `used_at` set (the existing copy-on-write rule, so a later edit creates a new version), the plan is generated (R3), the `ready` row is inserted, and the reservation ledger row is written. If the insert loses the `ux_interviews_one_open` race, the transaction rolls back and the request returns `INTERVIEW_ALREADY_ACTIVE`.

- **R3** The hidden plan is deterministic: no AI call at creation. `InterviewPlanner` builds it from the Career Profile version's ordered competencies (coverage weight, level expectations, scenario seeds, skills), the target level, the Duration and the selected Job Description's Document Analysis:

  - Start from each competency's `coverage_weight`; a Job Description `requiredSkills` entry whose `skillKey` maps to the competency adds `1.0`, a `niceToHaveSkills` entry adds `0.5`. Weights are then normalised to sum to 1.
  - `activeMinutes = durationLimitMinutes - 3` (the wrap-up window), minimum 1. Minutes per competency are the weight × `activeMinutes`, rounded to whole minutes with the rounding remainder given to the highest-weight competency.
  - `startingLevel` is the target level, except `ai_assessed` starts at `mid` (D-038).
  - The persisted `plan` JSON is `{ profileKey, profileVersion, rubricVersion, targetLevel, startingLevel, activeMinutes, wrapUpMinutes: 3, followUpCapPerCompetency: 2, competencies: [{ key, displayName, weight, minutes, targetLevel }] }`, ordered by the profile's competency order. It contains no rubric anchors, scoring dimensions or objectives.

  The same inputs always produce the same plan. The plan is never returned in full: only the coverage summary (R9).

- **R4** AI budget reservation and monthly cap use the existing `ai_usage_ledger` and rate card:

  - Configuration: `AiBudget:InputTokensPerMinute` (default 1200), `AiBudget:OutputTokensPerMinute` (default 300) and the existing `AiBudget:FxPhpPerUsd`; rates come from the reasoning model's `RateCard` entry.
  - `reservationPhp = round(durationLimitMinutes × (inputTokensPerMinute × inputRatePerMillion + outputTokensPerMinute × outputRatePerMillion) / 1,000,000 × fxPhpPerUsd, 2)`, minimum 0.01.
  - The month is the calendar month in `Asia/Manila`. `spentPhp` is the sum of `estimated_cost_php` of reconciled ledger rows in the month; `reservedPhp` is the sum of rows whose `reservation_status` is `reserved`. The reservation fits when `spentPhp + reservedPhp + reservationPhp ≤ monthly_budget_php`.
  - One reservation row per Interview: `operation_id = 'interview:<id>'`, `task_alias = 'interview.reservation'`, the reasoning model id, zero tokens, `estimated_cost_php = reservationPhp`, `reservation_status = 'reserved'`, usage metadata `{ "durationLimitMinutes": n }`. `interviews.reservation_ledger_entry_id` points at it.
  - Pause, abandon and expiry set the row to `released` with `reconciled_at`. Resume reserves a new row (the old one stays released). Complete sets the row to `reconciled`, records `actual_cost_php` as the sum of the Interview's turn ledger rows, and sets `reconciled_at`.
  - `GET /api/v1/bootstrap` gains `budget: { capPhp, spentPhp, reservedPhp, remainingPhp, warning }`, where `warning` is true at or above 80% of the cap (`spentPhp + reservedPhp >= 0.8 × capPhp`).
  - `PUT /api/v1/settings` accepts `monthlyBudgetPhp` (500–1,000) and `defaultDurationMinutes` (the six allowed values) alongside `theme`; `GET /api/v1/settings` returns them. Either may be omitted to leave it unchanged.

### Lifecycle and time

- **R5** Interview statuses and transitions:

  | From | Action | To | Notes |
  |---|---|---|---|
  | — | create (R2) | `ready` | Plan and reservation held. |
  | `ready` | `POST /start` | `active` | Sets `started_at`, `last_seen_at` and `last_checkpoint_at`; generates the opening Turn (R7). If that AI call fails, the Interview stays `ready` and the provider problem is returned. |
  | `active` | `POST /pause` | `paused` | Releases the reservation; `last_checkpoint_at = now`. |
  | `paused`, `interrupted` | `POST /resume` | `active` | Re-reserves; 409 `AI_BUDGET_LIMIT_REACHED` and stays paused when it doesn't fit. Past the window, 409 `INTERVIEW_RESUME_EXPIRED` "This interview can no longer be resumed.". |
  | `ready`, `active`, `paused`, `interrupted`, `expired` | `POST /complete` | `ended` | Adds a final heartbeat gap, sets `ended_at`, reconciles the reservation. No report yet. |
  | `ready`, `active`, `paused`, `interrupted`, `expired` | `POST /abandon` | `abandoned` | Releases the reservation, sets `abandoned_at`. Keeps answers; no report. |
  | `active` | stale heartbeat | `interrupted` | R6. |
  | `ready`, `active`, `paused`, `interrupted` | 7-day window passed | `expired` | R6; releases the reservation. Expired is readable and can still be Ended or Abandoned. |

  Any other action/status combination returns 409 `INTERVIEW_INVALID_STATE` with an action-specific detail: "Only a ready interview can start.", "Only an active interview can pause.", "Only a paused or interrupted interview can resume.", "This interview is already closed.", "This interview isn't active.". `GET` on an unknown id is 404 `INTERVIEW_NOT_FOUND` "Interview not found.".

- **R6** Time is server-authoritative and transitions are lazy; there are no background jobs:

  - `last_checkpoint_at` is set at creation and on start, each heartbeat, pause, resume, every persisted answer, and complete/abandon.
  - **Interrupted:** an `active` Interview whose `now - last_seen_at > 2 minutes` becomes `interrupted` the next time any Interview is read, listed or created. The sweep also releases its reservation.
  - **Expired:** an Interview in `ready`, `active`, `paused` or `interrupted` whose `now - last_checkpoint_at > 7 days` becomes `expired` during the same sweep, releasing its reservation.
  - The sweep runs before `GET /interviews`, `GET /interviews/{id}`, `POST /interviews` and before any state-changing action on the Interview. It only transitions this user's open Interview.
  - `POST /interviews/{id}/heartbeat` is allowed only on `active`: it adds `min(now - last_seen_at, 60s)` to `active_seconds`, sets `last_seen_at` and `last_checkpoint_at`, and returns 204. The first heartbeat after start adds `0`.
  - The hard limit is enforced by the server on heartbeat and on answers: once `active_seconds >= durationLimitMinutes × 60`, the Interview moves to `ended` and reconciles the reservation.
  - Warning thresholds are presentation only: the room shows a 90-minute warning only when the Duration exceeds 90 minutes.

### Text turn loop

- **R7** The text loop has no evaluation and no Directives; those are piece 5.

  - **Opening Turn:** `/start` makes one reasoning-model call (`TaskAliases.TextReasoning`) and persists turn `sequence = 1` with the question, its `competency_key`, `is_follow_up = false` and no answer.
  - **Answering:** `POST /interviews/{id}/answers` with `{ answerId, text }`, `answerId` a required UUID and `text` trimmed to 1–20,000 characters (`text` → "Write between 1 and 20,000 characters."). Only an `active` Interview accepts answers.
  - **Idempotency:** `answerId` is unique per Interview. A replay of an already-processed answer returns the stored answer and the Turn that followed it; it makes no AI call. If the previous attempt saved the answer but failed to generate the next Turn, the replay retries generation.
  - **Order:** the answer is saved and committed before the AI call, so a provider failure never loses it. The endpoint then returns the existing provider problem's Problem Details (502/503 mapping) with the Turn's question still present for the UI.
  - **Next question:** one reasoning call with the plan, the selected documents' analyses, the transcript so far and the new answer, treated as untrusted data inside clear delimiters, returning the structured shape `{ question, competencyKey, isFollowUp }`. `competencyKey` must be one of the plan's competencies; `isFollowUp` may not exceed the plan's `followUpCapPerCompetency` for that competency. On a violation the server makes one bounded correction call; if the correction also violates, the Turn is persisted as a primary question (coverage wins) rather than failing the answer.
  - **Wrap-up:** when the remaining active time is at most 3 minutes, the prompt instructs a closing question. When it is zero, the answer is persisted, no AI call is made, and the Interview ends (R6).
  - The response is `{ latestTurn, ended }` where `latestTurn` is the newest Turn (question and, when replayed, its answer). A new question is never generated for an `ended` Interview.

- **R8** Read endpoints:

  - `GET /api/v1/interviews` returns `[{ id, status, careerProfileKey, targetLevel, mode, channel, durationLimitMinutes, activeSeconds, updatedAt }]`, newest first, after the sweep.
  - `GET /api/v1/interviews/{id}` returns `{ id, status, careerProfileKey, profileVersionNumber, rubricVersion, targetLevel, startingLevel, targetRoleTitle, mode, channel, durationLimitMinutes, activeSeconds, coverage, reservationPhp, createdAt, startedAt, endedAt, abandonedAt }`; `coverage` is `[{ competencyKey, displayName, weight, minutes }]` only (R9). Unknown id is 404 `INTERVIEW_NOT_FOUND`.
  - `GET /api/v1/interviews/{id}/transcript` returns `[{ sequence, question, answer, competencyKey, isFollowUp, createdAt, answeredAt }]` in sequence order for any status. No rubric, plan internals or scoring instructions appear.

- **R9** The detail shape's `coverage` is the only plan information returned: competency display name, normalised weight and allocated minutes. Objectives, difficulty boundaries, adaptation rules, follow-up bookkeeping, rubric anchors and the plan JSON stay server-side.

### Web

- **R10** The web adds:

  - `/interviews/new`: setup form for Career Profile (published only), Target Level (including AI-assessed), Duration, Mode, Channel (Text only), optional Job Description version, optional Resume version, optional target role title; then a plan-summary step showing coverage rows (topic, minutes, weight) and the budget before **Start**. Voice is not offered. A budget warning appears when the bootstrap `warning` flag is set.
  - `/interviews/[id]`: the text room — transcript, current question, answer textarea with 20,000-character count and disabled submit while busy, pause and end actions (end confirms), heartbeat every 20 seconds and on visibility change, the 90-minute warning when applicable, and an ended state. It refreshes from the transcript endpoint and does not poll while the tab is hidden.
  - A resume card on Dashboard when an open (`ready`, `active`, `paused`, `interrupted`) Interview exists, linking to the room or setup review.
  - Copy: "Finish or abandon your open interview first.", "This interview can no longer be resumed.", "The monthly AI budget doesn't have room for this interview.", "Voice isn't available yet.", and the state-specific messages in R5.

### Docs, privacy and tests

- **R11** `docs/API_SPEC.md` §7 and §11 are updated to the routes, shapes and codes above (removing the report routes from this piece's section), `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql` gain the tables and columns, and `GLOSSARY.md` gains Ready, Active, Interview Plan, Turn, Answer and Reservation.

- **R12** No answer text, transcript, document text, plan JSON or target role title is written to logs or Problem Details; AI error messages keep their fixed text (the R19 pattern from piece 3). Answers, document analyses and Job Description titles are treated as untrusted data in prompts.

- **R13** Tests:

  - Unit: plan determinism and weighting (profile only, JD boost, normalisation, minute allocation, `ai_assessed` starting level); reservation formula and month boundary in Manila; lifecycle transition table including stale and expiry sweeps; turn validation (competency key, follow-up cap correction, wrap-up at 3 minutes).
  - Integration: creation validation and every rejection, reservation fit and release/reconcile, one-open enforcement (including concurrent create), start/pause/resume/expire/complete/abandon, heartbeat time accumulation and hard end, answer idempotency replay, saved-before-AI on provider failure, transcript shape, 401 signed out, antiforgery on every mutation, no AI call at creation.
  - Web: setup validation and plan summary, start → room, answer submit and busy state, pause/resume, end confirmation, budget warning, resume card.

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

## Out of scope

- Voice and Gemini Live: live tokens, transcript segments, audio, reconnects, voice consent copy (Phase 2).
- Learning Mode hints and explanations; Hinted Answer flagging (piece 5).
- Hidden evaluation, Directives, the rubric-scored report, report retry (piece 5).
- Interview history UI, Comparable Interviews trend, transcript/report viewing pages (piece 6).
- Deleting an Interview or any data, R2 tombstones (piece 6).
- Coding exercises, Monaco and code review (Phase 3).
- Background jobs, queues, SignalR or timers; all transitions are request-driven.
- Manual proficiency changes, Discovered Skills, Progress & Insights, learning recommendations (Phase 3).
- Any change to Career Profile content, document analysis or the AI provider adapter.
