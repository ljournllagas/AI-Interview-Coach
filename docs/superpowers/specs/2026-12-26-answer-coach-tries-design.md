# G7a: save the answer coach tries

**Tier:** Spec-only · **Status:** reviewed · **Branch:** feat/g7-answer-coach-tries (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: [handoff section 7A, G7](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins. Its migration merges after the one of [G11](./2026-12-26-question-a-score-design.md).

## Goal

Each new AI Answer Coach check replaces the old answer and its scores (D-114), so they are lost. Success: from this release on, the app keeps each try, so a later screen can show how an answer changed. This change has no screen and no route.

## Requirements

- **R1:** A new table `answer_coach_attempts` must hold `id`, `user_id` (cascade), `source`, `profile_key`, `source_item_id`, `profile_version`, `target_level`, `judged_level`, `answer` (varchar 2000), `evaluation` (jsonb, the shape of `answer_coach_evaluations.evaluation`), `weighted_score` (numeric(4,2), nullable), `model_id`, `prompt_version` and `evaluated_at`, with an index on `(user_id, source, profile_key, source_item_id, evaluated_at desc)`. The column types of the shared columns must match `answer_coach_evaluations`, and the table must have the same check constraints on `source`, `target_level` and `judged_level`.
- **R2:** Each successful AI check must insert one attempt in the transaction that writes the latest row. A request with the `answerId` of the latest row (a replay, which makes no AI call), a validation error or a failed AI call must insert nothing. An older `answerId` that is sent again makes a new AI check today, so it inserts an attempt.
- **R3:** The same transaction must keep the 20 newest attempts of that user, source, profile and item, and delete the older ones. "Newest" means `evaluated_at` descending, then `id` descending.
- **R4:** `weighted_score` must be the mean of the assessed dimensions with the rubric weights, rounded to 2 places with midpoints away from zero, as `ReportValidation` does. When no dimension is assessed, it must be null, and the check must still succeed.
- **R5:** The migration must copy each existing latest row to one attempt with `weighted_score` null. `Down` must drop the table.
- **R6:** The latest-row table, its API and the current pages must work as before.
- **R7:** Account export must hold the attempts in the property `answerCoachAttempts`, directly after `usageLedger`, ordered by source, profile key, item id, `evaluated_at` and `id`. Existing export tests fix the order of the properties before it. "Delete all data", account deletion, the tombstone replay script and the e2e test reset must remove them.
- **R8:** No log or usage row can hold an attempt's answer or feedback.
- **R9:** `docs/DECISION_LOG.md` (D-159), `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/SECURITY_PRIVACY.md`, `docs/API_SPEC.md` (export, deletion, replay and the coach write list), `docs/PRODUCT_SPEC.md` and `GLOSSARY.md` (**Answer coach history**) must describe the table.

## Decisions

- (user) The handoff's design applies.
- (default) Q7.3: save the tries now, without a route or a screen, because a lost try cannot come back.
- (default) Q7.1: copy the existing latest rows as first tries. Q7.2: keep 20.
- (default) Copied rows have no weighted score. A later screen can compute it from `evaluation`, and SQL does not repeat the C# rule.

## Deploy and rollback

An additive migration: migration first, then the API. A rollback of the migration drops the table. If only the API goes back to the previous release, the table stays, and the old "Delete all data" does not remove the attempts. Account deletion still removes them through the cascade. After such a rollback, before the new API goes back, a person must delete by hand each attempt that is older than an `all` row of the same user in `deletion_tombstones`.

## Out of scope

- The attempts route, "Your tries" and the compare view.
- A What's New entry: a learner sees no change.

## Implementation notes

1. Add the entity, its configuration, the `DbSet` with the same user query filter as `AnswerCoachEvaluation`, and the migration (backfill with `INSERT ... SELECT`).
2. `AnswerCoachService.EvaluateAsync`: insert and trim before the commit.
3. `AccountExportService`, `DeletionService`, `TestResetEndpoints`, `scripts/replay-tombstones.mjs` and its test.
4. Docs of R9.

Tests: in `AnswerCoachTests`, R2 (insert, replay, failure), R3 (the 21st try removes the oldest of that item only; the test moves its clock between tries), R7 (export and deletion) and R8 (the existing no-content logging test). R4 is a unit test, also for the case with no assessed dimension. R5 is a migration test with one existing row in `tests/InterviewCoach.IntegrationTests/Persistence/`, and `InitialMigrationTests` gets the new table in its list. The test reset of R7 is tested in `TestResetEndpointTests`, and the replay in the replay script test. R6: the existing tests pass.
