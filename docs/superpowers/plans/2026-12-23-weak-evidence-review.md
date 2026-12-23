# Weak-Evidence Review for Coding Lab and Practice Drills Implementation Plan

**Status:** reviewed

**Spec:** `docs/superpowers/specs/2026-12-23-weak-evidence-review-design.md`

> To execute or resume this plan, invoke /planning.

**Goal:** Put the latest failing Coding Lab attempt per challenge and the latest weak practice drill per source question into Today's Review, as sources `coding_attempt` and `practice_drill`, with deep links and timing-only `Mark reviewed`.

**Architecture:** A constraint-only migration widens `ck_review_completions_source`. `ReviewQueueRules` gains the two sources, keys, an eight-list `SelectSession` and a pure weak-drill JSON check. `ReviewQueueService` builds both lists with read-only, user-scoped `AsNoTracking` queries and completes them through the existing `/api/v1/review/complete` route. The web adds counts, labels, due labels and links to the review board. Export, deletion, test reset and the replay script already cover every `review_completions` row, so they get tests only.

## Global Constraints

- Every spec requirement R1–R11 applies with its exact values: source names `coding_attempt` and `practice_drill`; keys `{profileKey}:{challengeKey}` and the lowercase `D` drill id; round-robin order learning plan, quiz miss, drill, Prep Bank, glossary, explain back, coding attempt, practice drill; `MaxSessionItems` 5; `WeakReviewInterval` (2 days); weak drill `sum < 7 × count` over assessed dimensions with a 1–10 score, `null` entries ignored; copy strings exactly as R3, R4 and R8 write them.
- No AI call, no write to `coding_attempts`, `practice_drills`, mastery, Proficiency, the learning plan, reports or Prep Briefs (R6, Out of scope). Queries on those tables are `AsNoTracking` and never select `Code`, `Result`, `Feedback` or `Answer`.
- Never log evaluation JSON, code, answers or question text; catch `JsonException` silently (R4).
- Do not edit `docs/DECISION_LOG.md`, `GLOSSARY.md`, `docs/ROADMAP.md` or `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` (R10). List the needed text in the final report.
- One task, one commit, with its tests in the same commit. Commit subject: `task N: <summary>`.
- Never weaken or delete an existing test. Updating an assertion to the new contract (new count fields, the eight-value constraint) is allowed and must be named in the commit body.
- Run integration tests with `RateLimiting__Fallback__PermitLimit=100000` set.
- Gates before the last commit: repo root `dotnet test -v:q`; `node --test scripts/replay-tombstones.test.mjs`; from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.

## Choices

- The weak-drill rule is one pure method in `ReviewQueueRules`: `public static bool IsWeakPracticeDrillEvaluation(string? evaluationJson)`. It deserializes `PracticeDrillEvaluationView` with `new JsonSerializerOptions(JsonSerializerDefaults.Web)` (the options `PracticeDrillService` writes with), catches `JsonException`, and returns false for a null or blank string, a JSON `null`, null `Dimensions`, or no dimension left after dropping `null` entries and keeping `Assessed && Score is >= 1 and <= 10`. It returns `sum < 7 * count`. Reason: queue and completion share one rule, and unit tests cover every JSON case cheaply.
- Latest practice drill per source question uses one correlated subquery. With `d` the outer drill and `i` the inner drill, both `Status == PracticeDrillStatuses.Evaluated`, the inner filter is: `(d.SourceTurnId != null && i.SourceTurnId == d.SourceTurnId) || (d.SourceTurnId == null && d.SourcePrepBriefId != null && i.SourceTurnId == null && i.SourcePrepBriefId == d.SourcePrepBriefId && i.SourceQuestionIndex == d.SourceQuestionIndex) || (d.SourceTurnId == null && d.SourcePrepBriefId == null && i.Id == d.Id)`, ordered `OrderByDescending(i => i.EvaluatedAt ?? i.UpdatedAt).ThenByDescending(i => i.Id)`, selecting `i.Id` `.First()`; keep `d` where `d.Id` equals it. Put it in one private method `IQueryable<PracticeDrill> LatestEvaluatedDrills()` that returns `db.PracticeDrills.AsNoTracking()` filtered to the latest evaluated drill per source question; the queue projects from it and the completion adds `.Where(d => d.Id == drillId)`. Reason: R4 requires picking the latest in the database before loading `Evaluation`.
- Latest coding attempt per item uses the same pattern as `BuildExplainBackItemsAsync`: inner match on `CareerProfileKey` and `ChallengeKey`, ordered `CreatedAt DESC, Id DESC`. Reason: existing pattern.
- New queue integration tests, except the all-sources counts test in Task 4, go in a new file `tests/InterviewCoach.IntegrationTests/Progress/WeakEvidenceReviewTests.cs` with the same `[Collection("api")]`, `ApiFactory`, `IAsyncLifetime` setup, clock control and `Base` time as `ReviewQueueTests`. Its `InitializeAsync` and `DisposeAsync` run `DELETE FROM review_completions; DELETE FROM coding_attempts; DELETE FROM practice_drills;` plus whatever `ReviewQueueTests` cleans for profiles. Reason: `ReviewQueueTests` is already very large.
- Task 2 passes `0, 0` for the two new counts and empty lists for the two new sources in `GetAsync`, so the build stays green; Tasks 3 and 4 replace them. Reason: one task, one green commit.
- Rollback: `Down` deletes the two sources' completions and restores the six-value constraint (R1, R11); Task 1 tests it.

## Review Focus

- A malformed or wrong-shape drill evaluation (`{}`, `[]`, `"text"`, JSON `null`, `{"dimensions":null}`, `{"dimensions":"x"}`, `{"dimensions":[{"assessed":null}]}`) must be skipped and `GET /api/v1/review` must return 200 (Task 2 unit, Task 4 integration).
- A newer strong evaluated drill for the same source question must remove the older weak item; a later passing coding attempt must remove the coding item (Tasks 3 and 4).
- After `Mark reviewed`, an item must stay hidden for 2 days, and a newer failing coding attempt must make it due at once (Task 3).
- Another user's attempts and drills must never appear, and completing their keys must return 404 (Tasks 3 and 4).
- `Down` must delete only `coding_attempt` and `practice_drill` completions and restore the six-value constraint (Task 1).

### Task 1: Widen the review source constraint

**Covers:** R1, R11 (rollback test)
**Risk:** high — check-constraint change with a destructive `Down`.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/ReviewCompletionConfiguration.cs`, `src/InterviewCoach.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs` (generated)
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_AddWeakEvidenceReviewSources.cs` and `.Designer.cs` (generated with `dotnet ef migrations add AddWeakEvidenceReviewSources -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`)
- Create test: `tests/InterviewCoach.IntegrationTests/Persistence/WeakEvidenceReviewSourceMigrationTests.cs`
- Modify tests only if they fail after the migration: other `*MigrationTests.cs` with source-constraint asserts

- [ ] **Step 1: Write the failing tests** in `WeakEvidenceReviewSourceMigrationTests` (`[Collection("api")]`, cleanup `DELETE FROM review_completions;` in `InitializeAsync` and `DisposeAsync`), modelled on `StudyExplainBackAttemptMigrationTests`:
  - `Source_check_allows_weak_evidence_sources`: `ck_review_completions_source` definition contains `'coding_attempt'` and `'practice_drill'` and still contains all six earlier values; inserting one `coding_attempt` completion (key `dotnet:distinct-in-order`) and one `practice_drill` completion (key a lowercase GUID) succeeds; inserting source `answer_coach` fails with `PostgresException.SqlState == "23514"`.
  - `Down_migration_removes_weak_evidence_completions_and_restores_six_value_check`: insert one `coding_attempt`, one `practice_drill`, and one completion for each of the six earlier sources (`learning_plan`, `quiz_miss`, `drill`, `prep_bank`, `glossary`, `explain_back`); migrate to `AddStudyExplainBackAttempts`; assert the first two rows are gone and all six earlier rows stay; the constraint lacks `'coding_attempt'` and `'practice_drill'` and contains `'explain_back'`; a new `coding_attempt` insert fails with `23514`; `finally` migrates back to latest.
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~MigrationTests"`. Expected: FAIL (constraint rejects `coding_attempt`; migration `AddWeakEvidenceReviewSources` not found).
- [ ] **Step 3: Implement.** Change the constraint SQL in `ReviewCompletionConfiguration.cs` to `source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back','coding_attempt','practice_drill')`, generate the migration, then add `migrationBuilder.Sql("DELETE FROM review_completions WHERE source IN ('coding_attempt','practice_drill');");` as the first `Down` statement. Check the generated `Up` only drops and re-adds the constraint.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS, including every existing migration test.

### Task 2: Review rules and contracts

**Covers:** R2, the weak-drill rule from Terms
**Risk:** high — changes the `GET /api/v1/review` contract and implements the weak-drill threshold (REQUIRES-HUMAN business rule).

**Files:**
- Modify: `src/InterviewCoach.Application/Progress/ReviewQueueRules.cs`, `src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs`, `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs` (counts and `SelectSession` call only)
- Test: `tests/InterviewCoach.UnitTests/Progress/ReviewQueueRulesTests.cs`

**Interfaces:**
- Produces: `ReviewQueueRules.SourceCodingAttempt = "coding_attempt"`; `ReviewQueueRules.SourcePracticeDrill = "practice_drill"`; `static string CodingAttemptKey(string profileKey, string challengeKey)`; `static string PracticeDrillKey(Guid drillId)`; `static bool IsWeakPracticeDrillEvaluation(string? evaluationJson)`; eight-list `SelectSession<T>(learningPlan, quizMiss, drill, prepBank, glossary, explainBack, codingAttempt, practiceDrill, int maxItems = MaxSessionItems)`; `ReviewSourceCounts(int LearningPlan, int QuizMiss, int Drill, int PrepBank, int Glossary, int ExplainBack, int CodingAttempt, int PracticeDrill, int Total)`; `ReviewItemView` trailing `string? CodingChallengeKey = null, Guid? PracticeDrillId = null, Guid? PracticeDrillSourceInterviewId = null, Guid? PracticeDrillSourceJobDescriptionId = null`.

- [ ] **Step 1: Write the failing tests** in `ReviewQueueRulesTests`:
  - `CanonicalizeSource` returns `coding_attempt` and `practice_drill` for those inputs (with surrounding spaces).
  - `TryCanonicalizeItemKey("coding_attempt", ...)`: `dotnet:distinct-in-order` → true, same key; `dotnet`, `a:b:c`, `dotnet: x`, `:x` → false.
  - `TryCanonicalizeItemKey("practice_drill", ...)`: an uppercase GUID → true and lowercase `D`; `not-a-guid`, `{guid}:x` → false.
  - Eight-list `SelectSession` with one item per source and `maxItems: 8` returns all eight in the order learning plan, quiz miss, drill, Prep Bank, glossary, explain back, coding attempt, practice drill; with the default cap it returns the first five of that order; with only coding and practice lists of three each → 5 items alternating coding, practice, coding, practice, coding.
  - The 4-, 5- and 6-list overloads return the same items as before.
  - `IsWeakPracticeDrillEvaluation`: scores `[6,7]` assessed → true; `[7,7]` → false; `[10,3]` → true (6.5); `[6, null-score unassessed]` → true; an unassessed dimension with score 2 plus assessed `[8]` → false; score 0 or 11 ignored; `null`, `""`, `"null"`, `"{}"`, `"[]"`, `"\"text\""`, `{"dimensions":null}`, `{"dimensions":"x"}`, `{"dimensions":[{"assessed":null}]}` → false without throwing; `{"dimensions":[null,{"key":"k","displayName":"K","score":3,"assessed":true,"evidence":""}]}` → true.
  - Update the existing `new ReviewSourceCounts(...)` call to the nine-argument form (name it in the commit body).
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.UnitTests -v:q --filter "FullyQualifiedName~ReviewQueueRules"`. Expected: FAIL to compile.
- [ ] **Step 3: Implement** the members above. The 6-list overload delegates to the 8-list one with two `Array.Empty<T>()`. In `ReviewQueueService.GetAsync`, call the 8-list overload with `[]` for the two new lists and pass `0, 0` for the new counts.
- [ ] **Step 4: See it pass.** Same command, then `dotnet build -v:q`. Expected: PASS.

### Task 3: Coding items and completion

**Covers:** R3, R5 (coding part), R6 (coding part)
**Risk:** high — date-sensitive review scheduling.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs`
- Create test: `tests/InterviewCoach.IntegrationTests/Progress/WeakEvidenceReviewTests.cs`

**Interfaces:**
- Consumes: Task 2 members; `CodingChallengeCatalog.Find(string key)` returning `CatalogEntry?` with `entry.Challenge.Title`, `.CareerProfileKey`, `.CareerProfileDisplayName`.
- Produces: `private Task<IReadOnlyList<ReviewItemView>> BuildCodingAttemptItemsAsync(DateTimeOffset now, IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions, CancellationToken ct)`; `private Task<DocumentOutcome<ReviewCompletionView>> CompleteCodingAttemptAsync(string canonicalKey, DateTimeOffset now, CancellationToken ct)`.

- [ ] **Step 1: Write the failing tests** in `WeakEvidenceReviewTests`, with a helper `SeedCodingAttemptAsync(Guid userId, string challengeKey, string status, int passed, int total, DateTimeOffset createdAt, string? profileKey = null)` that inserts a `CodingAttempt` directly (profile key defaults to the catalog entry's; `Code` and `Result` placeholder values as `CodingAttemptTests` uses). Use a real catalog challenge, for example `distinct-in-order`.
  - `Coding_failing_latest_attempt_is_due_with_fields`: one `failed` attempt 2 of 5 at `Base` → one item: `source` `coding_attempt`, `itemKey` `{profileKey}:distinct-in-order`, `profileKey`, `profileDisplayName` from the catalog, `competencyKey` null, `title` the catalog title, `description` "Latest attempt passed 2 of 5 tests.", `dueAt` `Base`, `codingChallengeKey` `distinct-in-order`; `counts.codingAttempt` 1 and included in `counts.total`.
  - `Coding_zero_total_tests_description`: `compile_error` with 0 of 0 → description "Latest attempt did not run its tests."
  - `Coding_each_non_passed_status_is_due`: `failed`, `compile_error`, `runtime_error`, `timeout` on four challenges → four items.
  - `Coding_later_pass_clears_item`: `failed` at `Base`, `passed` at `Base + 1 minute` → no item; and `passed` then `failed` later → item.
  - `Coding_stale_challenge_and_profile_mismatch_are_skipped`: challenge key `removed-challenge` and a real challenge with profile key `other` → no items, status 200.
  - `Coding_completion_suppresses_for_two_days_and_new_failure_redues`: complete at `Base` → `nextReviewAt` `Base + WeakReviewInterval`; complete again at `Base + 1 hour` → same `completedAt` and `nextReviewAt`; GET at `Base + 1 day` → no item; GET at `nextReviewAt` → item; complete again, then a new `failed` attempt 1 minute after that `completedAt` → item due at once.
  - `Coding_completion_404s_and_400`: unknown challenge, profile mismatch key, no attempt, latest `passed`, another user's attempt → `REVIEW_ITEM_NOT_FOUND`; key `dotnet` → 400 itemKey.
  - `Coding_completion_does_not_change_attempts`: snapshot the user's `coding_attempts` rows (all columns) before and after completion → equal.
  - `Coding_other_user_attempts_never_appear`: user B's failing attempt is not in user A's queue.
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~WeakEvidenceReviewTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** both methods per R3 and R6, following `BuildDrillItemsAsync` and `CompleteExplainBackAsync`; split the key on the first `:`. Wire `GetAsync` (real list and count) and add the `SourceCodingAttempt` case to `CompleteAsync` before the `_` default.
- [ ] **Step 4: See it pass.** Same command, then `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~ReviewQueueTests"`. Expected: PASS.

### Task 4: Practice drill items and completion

**Covers:** R4, R5, R6 (practice drill part)
**Risk:** high — date-sensitive review scheduling and the weak-drill business rule.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Progress/WeakEvidenceReviewTests.cs`, `tests/InterviewCoach.IntegrationTests/Progress/ReviewQueueTests.cs`

**Interfaces:**
- Consumes: Task 2 members, the Choices predicate.
- Produces: `private Task<IReadOnlyList<ReviewItemView>> BuildPracticeDrillItemsAsync(...)` and `private Task<DocumentOutcome<ReviewCompletionView>> CompletePracticeDrillAsync(string canonicalKey, DateTimeOffset now, CancellationToken ct)` with the same parameter lists as Task 3.

- [ ] **Step 1: Write the failing tests** in `WeakEvidenceReviewTests`, with helpers that seed an ended interview with one turn and a Prep Brief with its job description, reusing the seeded published career profile version the way `PracticeDrillPersistenceTests` and `PracticeDrillTests` do (do not create a profile version), plus `SeedPracticeDrillAsync(Guid userId, ... source fields ..., string status, string? evaluationJson, DateTimeOffset? evaluatedAt)`. Build evaluation JSON with camelCase `dimensions` entries `{ key, displayName, score, assessed, evidence }`.
  - `Practice_weak_latest_drill_is_due_with_fields`: interview drill, scores `[6,7]` assessed, evaluated at `Base` → one item: `source` `practice_drill`, `itemKey` drill id lowercase, `practiceDrillId`, `practiceDrillSourceInterviewId` the interview id, `practiceDrillSourceJobDescriptionId` null, `profileKey` and `profileDisplayName`, `competencyKey` the drill key, `competencyDisplayName` resolved, `title` the trimmed question, `description` "Scored below target in your latest practice drill.", `dueAt` `Base`; `counts.practiceDrill` 1.
  - `Practice_mean_exactly_seven_is_not_due`: `[7,7]` → no item.
  - `Practice_malformed_evaluations_are_skipped`: one drill each with null `Evaluation`, `null`, `{}`, `[]`, `"text"`, `{"dimensions":null}`, `{"dimensions":"x"}`, `{"dimensions":[{"assessed":null}]}`, and no assessed dimension → GET returns 200 with no `practice_drill` items; a drill with `[null, {assessed: true, score: 3}]` → due.
  - `Practice_ready_and_answered_drills_are_ignored`: weak JSON on a `ready` and an `answered` drill → no item.
  - `Practice_newer_strong_drill_clears_and_newer_weak_drill_replaces`: same turn, weak at `Base`, strong at `Base + 1 hour` → no item; then a weak one at `Base + 2 hours` → one item whose key is the newest drill id.
  - `Practice_prep_brief_drills_group_by_question_and_link_job_description`: two weak drills on brief question 0 (older, newer) and one on question 1 → two items (newest for question 0, and question 1); each has `practiceDrillSourceJobDescriptionId`, `competencyKey` null and `competencyDisplayName` "Prep brief question".
  - `Practice_completion_suppresses_for_two_days`: complete → `nextReviewAt` `Base + WeakReviewInterval`; repeat → unchanged; hidden at `Base + 1 day`; due at `nextReviewAt`.
  - `Practice_completion_404s_and_400`: unknown id, `answered` drill, an older drill superseded by a newer evaluated drill, a strong latest drill, another user's drill → `REVIEW_ITEM_NOT_FOUND`; `not-a-guid` → 400 itemKey.
  - `Practice_completion_does_not_change_drills`: snapshot the user's `practice_drills` rows before and after → equal.
  - `Practice_other_user_drills_never_appear`.
  - `Queue_counts_and_cap_with_all_sources`, in `tests/InterviewCoach.IntegrationTests/Progress/ReviewQueueTests.cs` because its private seed helpers already cover the six earlier sources: add `DELETE FROM coding_attempts; DELETE FROM practice_drills;` to its cleanup and copy the coding and practice seed helpers into it. Seed one due item for each of the eight sources, plus a second coding and a second practice item; seed the learning-plan item on a competency that no seeded practice drill or coding attempt maps to, because Mastery counts both as evidence and could make the plan item not due → `items.Count` 5 in the order learning plan, quiz miss, drill, Prep Bank, glossary; `counts` equal 1 for each of the first six sources, `codingAttempt` 2, `practiceDrill` 2; `totalCount` 10.
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~WeakEvidenceReviewTests|FullyQualifiedName~ReviewQueueTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** both methods per R4 and R6 with the Choices predicate and `IsWeakPracticeDrillEvaluation`. Profile key, profile display name, competency display name and job description id lookups are cached per id for one call. Wire `GetAsync` and add the `SourcePracticeDrill` case to `CompleteAsync` before the `_` default.
- [ ] **Step 4: See it pass.** Same command, then `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~ReviewQueueTests|FullyQualifiedName~PracticeDrill"`. Expected: PASS.

### Task 5: Lifecycle coverage

**Covers:** R7
**Risk:** high — export, deletion and reset of persisted user data.

**Files:**
- Test: `tests/InterviewCoach.IntegrationTests/Progress/WeakEvidenceReviewTests.cs`, `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`

- [ ] **Step 1: Write the tests.**
  - `Export_contains_weak_evidence_completions_and_is_isolated`: user A completes one coding and one practice item; `/api/v1/account/export` text contains `"coding_attempt"`, `"practice_drill"` and both item keys; user B's export contains neither key.
  - `Delete_all_data_removes_weak_evidence_completions_and_keeps_other_user`: follow `AllDataDeletionTests` for the recent-sign-in requirement and request shape.
  - `Account_delete_removes_weak_evidence_completions_and_keeps_other_user`: follow `GlossaryProgressTests.Account_delete_removes_glossary_progress_and_preserves_other_user`.
  - `TestResetEndpointTests.Reset_returns_204_twice_and_clears_mutable_state`: seed one `coding_attempt` and one `practice_drill` completion and assert zero `review_completions` rows of those sources after reset.
- [ ] **Step 2: Run them.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~WeakEvidenceReviewTests|FullyQualifiedName~TestResetEndpointTests"` and `node --test scripts/replay-tombstones.test.mjs`. Expected: PASS without production changes (these are regression guards for R7). If one fails, fix the lifecycle code it names and say so in the commit body.
- [ ] **Step 3: Commit** the tests.

### Task 6: Web Today's Review sources

**Covers:** R8
**Files:**
- Modify: `web/src/lib/review/types.ts`, `web/src/components/review/review-queue-board.tsx`
- Test: `web/src/lib/review/types.test.ts`, `web/src/components/review/review-queue-board.test.tsx`, `web/src/components/review/review-queue-card.test.tsx`

**Interfaces:**
- Produces: `ReviewSourceCounts.codingAttempt?: number`, `.practiceDrill?: number`; `ReviewItemView.codingChallengeKey?`, `.practiceDrillId?`, `.practiceDrillSourceInterviewId?`, `.practiceDrillSourceJobDescriptionId?` (each `string | null`).

- [ ] **Step 1: Write the failing tests.**
  - `types.test.ts`: normalized counts include `codingAttempt` and `practiceDrill` (`toCount`, total includes them); breakdown `1 coding challenge` / `2 coding challenges` and `1 practice drill` / `2 practice drills`, placed after explanations; labels `Coding Lab` and `Practice drill`; `formatReviewDueLabel` → `Attempted {date}` and `Evaluated {date}`. Update existing exact `counts` `toEqual` objects to include `codingAttempt: 0, practiceDrill: 0` (name them in the commit body).
  - `review-queue-board.test.tsx`: coding item → link `Open challenge {title}` with href `/coding?challenge=distinct-in-order`; practice interview item → `Open practice drill {title} Evaluated {date}` with href `/practice/{id}` and `Open report {…}` with href `/interviews/{interviewId}#report-questions`; practice Prep Brief item → `Open prep brief {…}` with href `/job-descriptions/{jobId}#prep-brief` and no `Open report`; items with the link fields null show no link and still show `Mark reviewed {suffix}`; two practice items with the same question and different evaluated dates have distinct `Mark reviewed` names; clicking `Mark reviewed` on a coding item posts `{ source: "coding_attempt", itemKey }`.
  - `review-queue-card.test.tsx`: counts with `codingAttempt: 1, practiceDrill: 2` render the breakdown text including `1 coding challenge` and `2 practice drills`.
- [ ] **Step 2: See it fail.** Run `npx vitest run src/lib/review src/components/review` from `web/`. Expected: FAIL.
- [ ] **Step 3: Implement** per R8: types, normalization, labels, breakdown, due labels; `itemAriaSuffix` appends `formatReviewDueLabel(item)` for `practice_drill`; the three link branches with the board's existing link classes.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 7: Docs and gates

**Covers:** R10, R11
**Files:**
- Modify: `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/PRODUCT_SPEC.md`, `docs/SECURITY_PRIVACY.md`

- [ ] **Step 1: Update docs.** `API_SPEC.md`: add `coding_attempt` and `practice_drill` to the review sources with their keys, due and completion rules, `counts.codingAttempt`, `counts.practiceDrill`, and the four new item fields. `DATABASE_SCHEMA.md`: schema version `2.10` → `2.11` and the eight-value `review_completions` source list. `schema.sql`: the eight-value `ck_review_completions_source`. `PRODUCT_SPEC.md`: Today's Review sources and both weak rules (failing latest attempt; mean assessed score below 7 of 10). `SECURITY_PRIVACY.md`: completions may name a coding challenge or a practice drill id; no code, answer or evaluation text is copied; `Down` deletes those completions. State deploy order migration → API → web and rollback order web → API → `Down`.
- [ ] **Step 2: Run all gates** from Global Constraints. Expected: all PASS. Report each result and the exact `DECISION_LOG.md`, `GLOSSARY.md` (`Today's Review`, `Review Completion` source list) and handoff text the integrator must add.
