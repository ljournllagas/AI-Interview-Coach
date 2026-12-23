# Weak-Evidence Review for Coding Lab and Practice Drills (R3-6)

**Tier:** Full · **Status:** reviewed · **Branch:** feat/r3-weak-review (from feat/learning-round-3)

**Goal:** A learner's failed Coding Lab attempts and below-target Practice Drill answers stay buried in history. Today's Review never brings them back, so the evidence of a weak spot does not turn into spaced practice. After this change, the latest failing attempt at a coding challenge and the latest weak practice drill for a source question become due items in Today's Review, with deep links back to the work. Success: these items appear only for the signed-in user and only under the rules below; a later pass or a strong evaluation removes them; `Mark reviewed` hides them for 2 days and changes nothing else; and the six existing sources behave as before.

Product and domain context: `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` §3 R3-6 and §4; `GLOSSARY.md` (`Today's Review`, `Review Completion`, `Coding Lab`, `Practice Drill`); `docs/DECISION_LOG.md` D-101 (review queue); `docs/API_SPEC.md` Review section; the R3-5 spec `docs/superpowers/specs/2026-12-23-explain-back-persistence-design.md` (same queue pattern).

**Risk (REQUIRES-HUMAN):** widened `ck_review_completions_source` and its `Down` path; date-sensitive review scheduling; the weak-drill threshold (a business rule); lifecycle coverage of the new completion values.

**Autonomy note:** The owner ran this work autonomously and pre-approved recommended answers. The orchestrator made every Decision below, so each one is tagged `(default)`.

## Terms

- **Coding item:** one (career profile key, challenge key) pair from the user's `coding_attempts`. Its latest attempt is the row with the greatest `(CreatedAt, Id)`.
- **Weak coding item:** a coding item whose latest attempt has `Status` other than `passed` (for example `failed`, `compile_error`, `runtime_error`, `timeout`).
- **Drill source question:** the question a practice drill retries. For an interview drill it is `SourceTurnId`; for a Prep Brief drill it is the pair `(SourcePrepBriefId, SourceQuestionIndex)`. A drill with none of these is its own source question.
- **Latest evaluated drill:** for one drill source question, the drill with `Status = evaluated` and the greatest `(EvaluatedAt, Id)`. Drills that are `ready` or `answered` are ignored.
- **Weak practice drill:** a latest evaluated drill whose stored `Evaluation` JSON reads as `PracticeDrillEvaluationView` and has at least one dimension with `Assessed = true` and `Score` between 1 and 10, and whose mean score over those dimensions is below 7. In integers: `sum < 7 × count`. On the 0–100 scale this is below 70, the Mastery `proficient` threshold in `LearningPlanRules`. The match is not exact: Mastery rounds the scaled mean, so a mean from 6.95 to 6.99 counts as 70 there but is weak here. A `null` entry in `dimensions` is ignored and the other dimensions still count, as Mastery's `ScoreFromJson` does. A stored JSON `null`, a `dimensions` value that is null or missing, or JSON of the wrong shape means not weak.

## Requirements

**R1 — Migration.**
- Change the source check constraint in `ReviewCompletionConfiguration.cs` to `source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back','coding_attempt','practice_drill')`.
- Generate migration `AddWeakEvidenceReviewSources` with the EF tool, so the model snapshot updates. `Up` drops and re-adds `ck_review_completions_source` with the eight values. No other schema change.
- `Down` runs `DELETE FROM review_completions WHERE source IN ('coding_attempt','practice_drill');`, then restores the six-value constraint from R3-5.

**R2 — Rules and contracts.**
- `ReviewQueueRules`: add `SourceCodingAttempt = "coding_attempt"` and `SourcePracticeDrill = "practice_drill"`; `CanonicalizeSource` accepts both.
- `CodingAttemptKey(string profileKey, string challengeKey)` returns `{profileKey}:{challengeKey}`. `TryCanonicalizeItemKey` handles `coding_attempt` like `drill`: exactly two segments split on `:`, each passing `IsSegmentToken`.
- `PracticeDrillKey(Guid drillId)` returns the id in lowercase `D` format. `TryCanonicalizeItemKey` handles `practice_drill` like `learning_plan`: one GUID segment, canonicalized to lowercase `D`.
- `SelectSession` gains `codingAttempt` and `practiceDrill` lists after `explainBack`. Round-robin order: learning plan, quiz miss, drill, Prep Bank, glossary, explain back, coding attempt, practice drill. The cap stays `MaxSessionItems` (5). The existing 4-, 5- and 6-list overloads keep working by passing empty lists.
- `ReviewSourceCounts` gains `int CodingAttempt` and `int PracticeDrill` after `ExplainBack` and before `Total`. `Total` includes them.
- `ReviewItemView` gains trailing optional fields: `string? CodingChallengeKey = null`, `Guid? PracticeDrillId = null`, `Guid? PracticeDrillSourceInterviewId = null`, `Guid? PracticeDrillSourceJobDescriptionId = null`.

**R3 — Coding items.**
- Read `CodingAttempts` with `AsNoTracking`, which is user-scoped by the existing query filter. Take the latest attempt for each `(CareerProfileKey, ChallengeKey)`, selecting only `CareerProfileKey`, `ChallengeKey`, `Status`, `PassedTests`, `TotalTests`, `CreatedAt` and `Id`; never load `Code`, `Result` or `Feedback`.
- An item is due when the latest attempt is weak. Skip it when `CodingChallengeCatalog.Find(challengeKey)` is null or `entry.Challenge.CareerProfileKey` differs from the row's.
- Suppress it with `ReviewQueueRules.IsFixedIntervalSuppressed(completion.CompletedAt, latestAttempt.CreatedAt, completion.NextReviewAt, now)`, using the `coding_attempt` completion for its key. So a new failing attempt after `Mark reviewed` makes it due again at once, and a new pass removes it.
- Item fields:
  - `Source` `coding_attempt`; `ItemKey` from `CodingAttemptKey`.
  - `ProfileKey` = the row's profile key; `ProfileDisplayName` = `entry.Challenge.CareerProfileDisplayName`.
  - `CompetencyKey` and `CompetencyDisplayName` = null.
  - `Title` = `entry.Challenge.Title`.
  - `Description` = "Latest attempt passed {PassedTests} of {TotalTests} tests." when `TotalTests > 0`, else "Latest attempt did not run its tests."
  - `DueAt` = latest attempt `CreatedAt`; `CodingChallengeKey` = the challenge key; every other optional field null.
- Order: `DueAt` ascending, then profile key ordinal, then challenge key ordinal.

**R4 — Practice drill items.**
- Read `PracticeDrills` with `AsNoTracking` and `Status = evaluated`. Pick the latest evaluated drill per drill source question in the database, with a correlated subquery as `BuildExplainBackItemsAsync` does, so `Evaluation` is loaded only for those rows. Select `Id`, `SourceInterviewId`, `SourceTurnId`, `SourcePrepBriefId`, `SourceQuestionIndex`, `CareerProfileId`, `CareerProfileVersionId`, `CompetencyKey`, `Question`, `Evaluation`, `EvaluatedAt` and `UpdatedAt`; never load `Answer`. `EvaluatedAt` null counts as `UpdatedAt` for ordering and for the item date.
- An item is due when the latest evaluated drill is weak. A null `Evaluation` column, a stored JSON `null`, `dimensions` null or missing, JSON of the wrong shape (`JsonException` caught, nothing logged), or no assessed dimension with a 1–10 score after `null` entries are dropped means not weak, and the drill is skipped. No malformed row may make `GET /review` fail.
- Suppress it with `IsFixedIntervalSuppressed(completion.CompletedAt, evaluatedAt, completion.NextReviewAt, now)`, using the `practice_drill` completion for its key.
- Item fields:
  - `Source` `practice_drill`; `ItemKey` from `PracticeDrillKey(drill.Id)`; `PracticeDrillId` = drill id.
  - `ProfileKey` from `CareerProfiles.ProfileKey` for `CareerProfileId`, and `ProfileDisplayName` from `CareerProfileVersions.DisplayName` for `CareerProfileVersionId`; null when not found.
  - For a Prep Brief drill (`SourcePrepBriefId` not null), `CompetencyKey` is null, because these drills store the placeholder key `prep-brief`, and `CompetencyDisplayName` is "Prep brief question". For an interview drill, `CompetencyKey` = drill `CompetencyKey` when non-empty, else null. When the key is null, `CompetencyDisplayName` is null; otherwise it is the competency display name for the drill's profile version, found the way `PracticeDrillService.ViewAsync` finds it, falling back to the key.
  - `Title` = the drill `Question`, trimmed.
  - `Description` = "Scored below target in your latest practice drill."
  - `DueAt` = the evaluated-at time.
  - For an interview drill, `PracticeDrillSourceInterviewId` = `SourceInterviewId`. For a Prep Brief drill, `PracticeDrillSourceJobDescriptionId` = the job description id reached through `PrepBriefs` → `JobDescriptionVersions` → `JobDescriptions`, or null when that chain is missing.
- Cache profile, version, competency and job-description lookups per id within one queue build.
- Order: `DueAt` ascending, then drill id string ordinal.

**R5 — Queue response.** `ReviewQueueService.GetAsync` builds both new lists, passes all eight to `SelectSession`, and fills the new counts. `nextReviewAt` keeps its current learning-plan meaning.

**R6 — Complete a new item.** `POST /api/v1/review/complete` adds two cases to the `CompleteAsync` switch; the `_ =>` default stays Prep Bank.
- `coding_attempt`: invalid key → the existing 400 `itemKey` error. Catalog entry missing or with another profile key, no attempt, or latest attempt `passed` → `404 REVIEW_ITEM_NOT_FOUND`.
- `practice_drill`: invalid key → the existing 400 `itemKey` error. Drill missing, not evaluated, not the latest evaluated drill for its source question, or not weak → `404 REVIEW_ITEM_NOT_FOUND`.
- When the item is already suppressed, return the existing completion unchanged. Else upsert with `NextReviewAt = now + ReviewQueueRules.WeakReviewInterval` (2 days).
- Completion changes timing only. It never writes `coding_attempts`, `practice_drills`, mastery, Proficiency, the learning plan or any report.

**R7 — Lifecycle.** No code change is needed; tests must prove it.
- `AccountExportService` already exports every `review_completions` row; an integration test proves `coding_attempt` and `practice_drill` rows appear in the export.
- `DELETE /data` (`DeletionService.DeleteAllAsync` deletes `ReviewCompletions`), account deletion (the `users` cascade) and test reset (`review_completions` is in the `TRUNCATE` list) remove them; integration tests prove each leaves zero rows of both sources.
- `scripts/replay-tombstones.mjs` already runs `DELETE FROM review_completions WHERE user_id = …` for every source; no script change. `node --test scripts/replay-tombstones.test.mjs` must still pass.
- Deleting a challenge's attempts or a drill's source leaves orphan completions, as other sources do (D-101); they match no item and are harmless.

**R8 — Web: Today's Review.**
- `web/src/lib/review/types.ts`:
  - `ReviewSourceCounts` gains `codingAttempt?: number` and `practiceDrill?: number`, normalized with `toCount` and included in the total.
  - `ReviewItemView` gains optional `codingChallengeKey`, `practiceDrillId`, `practiceDrillSourceInterviewId` and `practiceDrillSourceJobDescriptionId`, each `string | null`.
  - Source labels: `coding_attempt` → "Coding Lab"; `practice_drill` → "Practice drill".
  - The breakdown adds "1 coding challenge" / "{n} coding challenges" and "1 practice drill" / "{n} practice drills", after explanations.
  - `formatReviewDueLabel` returns `Attempted {date}` for `coding_attempt` and `Evaluated {date}` for `practice_drill`.
- `review-queue-board.tsx`:
  - A `coding_attempt` item with `codingChallengeKey` gets an `Open challenge` link to `/coding?challenge={encodeURIComponent(key)}`, with accessible name `Open challenge {suffix}`.
  - A `practice_drill` item with `practiceDrillId` gets an `Open practice drill` link to `/practice/{id}`, with accessible name `Open practice drill {suffix}`. It also gets an `Open report` link to `/interviews/{practiceDrillSourceInterviewId}#report-questions` when that id is present, or an `Open prep brief` link to `/job-descriptions/{practiceDrillSourceJobDescriptionId}#prep-brief` when that id is present, with accessible names `Open report {suffix}` and `Open prep brief {suffix}`.
  - Links use the board's existing link classes (`min-h-11` tap target). `suffix` is `itemAriaSuffix(item)`. For `practice_drill` items, `itemAriaSuffix` appends the item's `formatReviewDueLabel` text (for example `Evaluated 23 Dec 2026`), because the same question can be drilled from two sources. Two drills of the same question evaluated on the same Manila day still share a name; that is accepted.
- `review-recall-card.tsx` renders nothing new for these sources. `Mark reviewed` uses the existing completion flow unchanged.
- An item whose link fields are missing shows no link and still offers `Mark reviewed`.

**R9 — Tests.**
- Unit (`ReviewQueueRulesTests`): both sources canonicalize; key canonicalization for both (valid, extra segment, whitespace, non-GUID, uppercase GUID → lowercase); eight-list round-robin order and the cap; the old overloads still return the same items; the `new ReviewSourceCounts(...)` call updated.
- Integration (`ReviewQueueTests` or a new `WeakEvidenceReviewTests`):
  - Coding: a latest failing attempt is due; a later pass removes it; an earlier fail with a later pass is not due; each non-passed status is due; a stale challenge key and a profile-key mismatch are skipped; suppression after completion; a new failing attempt after completion is due again; other user's attempts never appear; the description text for `TotalTests > 0` and `= 0`.
  - Practice drills: mean below 7 is due; mean exactly 7 is not due; unassessed dimensions and null scores are ignored; no assessed dimension is skipped; a null `Evaluation` column, a stored JSON `null`, `dimensions` null, and wrong-shape JSON (`{}`, `[]`, `"text"`, `{"dimensions":"x"}`, `{"dimensions":[{"assessed":null}]}`; the column is `jsonb`, so invalid JSON text cannot be stored) are each skipped and the queue returns 200; `[null, {assessed: true, score: 3}]` is due (the null entry is ignored); a Prep Brief drill item has a null competency key; `ready` and `answered` drills are ignored; a newer strong evaluated drill for the same turn removes the older weak one; a newer weak drill replaces it with its own key; Prep Brief drills group by brief and question index and carry the job description id; interview drills carry the source interview id; other user's drills never appear.
  - Completion for both sources: 400 for a malformed key; each 404 case in R6; another user's challenge attempts or drill id → 404; upsert sets `NextReviewAt` 2 days later; a repeat call while suppressed returns the same completion; `coding_attempts` and `practice_drills` rows are unchanged after completion (compare before and after).
  - Counts, `totalCount`, and the cap with items from all eight sources.
  - Lifecycle: export contains both sources; `DELETE /data`, account deletion and test reset each leave zero rows of both sources.
  - Migration: a new `WeakEvidenceReviewSourceMigrationTests.cs` modelled on `StudyExplainBackAttemptMigrationTests.cs`, asserting the eight-value constraint after `Up`, that `coding_attempt` and `practice_drill` rows insert, and an isolated `Down` to `AddStudyExplainBackAttempts` that deletes those rows, keeps the other six sources' rows, and restores the six-value constraint. Update existing source-constraint asserts in other migration tests only as needed for them to pass after the new migration; do not drop any assertion.
- Web: `types` tests for counts, normalization, labels, breakdown and due labels; `review-queue-board.test.tsx` for each new link, its href, its accessible name, the missing-field cases, the practice-drill accessible-name suffix, and `Mark reviewed` on a new-source item; `review-queue-card.test.tsx` for the breakdown text with the new counts.

**R10 — Docs.**
- `docs/API_SPEC.md`: review sources, keys, counts and the new item fields.
- `docs/DATABASE_SCHEMA.md`: schema version 2.10 → 2.11 and the eight-value source constraint; the same constraint in `docs/database/schema.sql`.
- `docs/PRODUCT_SPEC.md`: Today's Review sources and the two weak rules.
- `docs/SECURITY_PRIVACY.md`: review completions may now name a coding challenge or a practice drill id; no code, answer or evaluation text is copied.
- The integrator updates `DECISION_LOG.md`, `GLOSSARY.md`, `ROADMAP.md` and the handoff table; the implementer lists the exact text needed.

**R11 — Deploy order.** Migration, then API, then web, in one release. Rollback order: web, then API, then run `Down`. `Down` permanently deletes every `coding_attempt` and `practice_drill` review completion (REQUIRES-HUMAN). A web build without this change shows the raw source label and no link for the new items; it does not crash.

## Decisions

- Source names `coding_attempt` and `practice_drill`. (default) `drill` already means Interview Drills, so the new names must differ.
- Coding key `{profileKey}:{challengeKey}`. (default) The handoff asks for one item per (profile, challenge), and the `drill` key uses the same two-segment shape.
- Practice drill key is the drill id, and only the latest evaluated drill per source question can be due. (default) Each retry creates a new drill, so the drill id is stable and canonical; grouping by source question lets a later strong retry clear the item.
- Weak drill means mean assessed score below 7 of 10. (default) It uses stored rubric scores only and follows the Mastery `proficient` threshold of 70 (except the rounding edge in Terms). `TargetLevel` and `JudgedLevel` are not used: Prep Brief drills store `ai_assessed` and a fixed `mid`, and interview drills copy `JudgedLevel` from the source answer, not the drill's own evaluation.
- Both sources use the 2-day `WeakReviewInterval` and are due as soon as the weak evidence exists. (default) Same rule as `quiz_miss` and `explain_back`.
- A drill with no assessed dimensions is not due. (default) There is no evidence to call it weak.
- Deep links only; no in-place recall card. (default) Coding and drill work needs the full Coding Lab and drill room.
- Return ids, not hrefs, in `ReviewItemView`. (default) Existing items return ids and the board builds links.
- The coding description shows test counts; no code, compiler output or feedback text. (default) No content in the queue; counts are not sensitive.
- No change to export, deletion, test reset or the replay script. (default) They already handle every `review_completions` row; tests prove it.

## Out of scope

- Answer Coach evaluations as a review source (the handoff defers it).
- An in-place recall card for coding or drill items.
- Starting a new practice drill or coding attempt from the review page.
- Any change to mastery, Proficiency, reports, the learning plan or Prep Briefs.
- Learning activity timeline changes.
- New Playwright e2e for these sources. (default) A coding attempt needs the code runner and a practice drill needs an AI evaluation, so e2e cannot create the evidence without a live provider; integration and component tests cover the rules and links. Existing review e2e specs must still pass where they can run.

## States

- No coding attempts or drills: both lists are empty and the queue behaves as today.
- A challenge removed from the catalog, or a profile-key mismatch: the coding item is skipped; completion returns 404.
- Malformed or null drill evaluation JSON: the drill is skipped; the queue returns 200; nothing is logged.
- Prep Brief whose job description is gone: the drill item has no source link and still shows `Open practice drill`.
- Source interview or Prep Brief deleted: the drill rows cascade away, so the item disappears; its completion becomes an orphan.
- Concurrent `Mark reviewed` from two tabs: the existing unique-key upsert handles it.
- Dates use Asia/Manila only for display and `today`, as the existing queue does.
