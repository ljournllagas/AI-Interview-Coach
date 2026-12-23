# Persisted Explain It Back Attempts and Recall Review Implementation Plan

**Status:** approved

**Spec:** `docs/superpowers/specs/2026-12-23-explain-back-persistence-design.md`

> To execute or resume this plan, invoke /planning.

**Goal:** Save self-checked Explain it back attempts per lesson prompt, show their history under the prompt, and put prompts whose latest attempt missed key points into Today's Review as source `explain_back`.

**Architecture:** A new user-owned table `study_explain_back_attempts` (cascade from `study_lessons` and `users`) holds attempts; `StudyService` gains save and list methods behind two Study lesson routes. `ReviewQueueService` derives `explain_back` items from the latest attempt per (lesson, prompt), exactly like `quiz_miss`, and completes them through the existing `/api/v1/review/complete` route. The web adds save and history to `StudyExplainBack` and a new source to the review board and recall card.

## Global Constraints

- Every spec requirement R1–R12 applies with its exact values: limits 2,000 characters (trimmed), 2–5 key points, prompt id ≤ 20 characters matching `e[1-9][0-9]*`, newest 10 per prompt, `MaxSessionItems` 5, `WeakReviewInterval`, copy strings as written in R2, R5, R8 and R9.
- No AI call, no ledger row, no consent change, no mastery, Proficiency, learning-plan or learning-activity change (R2, Out of scope).
- Explanation text is never written to logs (R2).
- Do not edit `docs/DECISION_LOG.md`, `GLOSSARY.md`, `docs/ROADMAP.md` or `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` (R11). List the needed text in the final report.
- One task, one commit, with its tests in the same commit. Commit subject: `task N: <summary>`.
- Never weaken or delete an existing test. Updating an assertion to the new contract (new count field, new table in a list, the mount GET) is allowed and must be named in the commit body.
- Run integration tests with `RateLimiting__Fallback__PermitLimit=100000` set.
- Gates before the last commit: repo root `dotnet test -v:q`; `node --test scripts/replay-tombstones.test.mjs`; from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.

## Choices

- Service methods live in `StudyService` (it already owns quiz attempts) and use `new DocumentOutcome<T>.Invalid(errors)` with a `Dictionary<string, string[]>` to collect field errors, as `ReviewQueueService.CompleteAsync` does. Reason: existing pattern for multi-field 400s.
- Retention uses `db.Database.BeginTransactionAsync(ct)` like `AnswerCoachService`, then `SaveChangesAsync`, then one `ExecuteDeleteAsync` on `db.StudyExplainBackAttempts.Where(row => row.StudyLessonId == lessonId && row.PromptId == promptId && !keepIds.Contains(row.Id))`, where `keepIds` is an `IQueryable<Guid>` (same lesson and prompt, `OrderByDescending(CreatedAt).ThenByDescending(Id).Take(10).Select(Id)`) that is never materialized, so EF sends it as a subquery inside the one `DELETE`. Never call `ToListAsync` on `keepIds`: a materialized list read before another save commits can delete that save's row. The user filter comes from the global `IUserOwned` query filter. Reason: set-based, no tracked removes (R2).
- Add a six-list `SelectSession` overload. `GetAsync` calls it. The existing four- and five-list overloads delegate with `Array.Empty<T>()`. Reason: existing callers and tests keep compiling (R4).
- Prompt-id canonical check is a new `public static bool IsCanonicalExplainBackPromptId(string? promptId)` in `ReviewQueueRules`; `StudyService` calls it. Reason: one rule shared by save, queue and completion.
- Rollback: `Down` drops the table and the `explain_back` completions (R1, R12); the migration test covers it.

## Review Focus

- A malformed stored prompt (id longer than 20, or fewer than 2 key points) must give 400 `promptId`, never 500 (Task 3).
- Two saves for one prompt at 10 attempts must both return 201 and the list must show at most 10 (Task 3).
- Another user's lesson id must give 404 on save and list, and attempts must never appear for another user (Task 3).
- A weak latest attempt must be due immediately, suppressed for 2 days after `Mark reviewed`, and due again after a newer weak attempt; a strong latest attempt must not be due (Task 4).
- Workspace delete, `DELETE /data`, account deletion and test reset must each leave zero attempt rows (Task 5).

### Task 1: Table, configuration and migration

**Covers:** R1, R12 (rollback test)
**Risk:** high — new table with learner free text and a widened check constraint.

**Files:**
- Create: `src/InterviewCoach.Domain/Study/StudyExplainBackAttempt.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/StudyExplainBackAttemptConfiguration.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_AddStudyExplainBackAttempts.cs` and `.Designer.cs` (generated)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`, `src/InterviewCoach.Infrastructure/Persistence/Configurations/ReviewCompletionConfiguration.cs`, `src/InterviewCoach.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs` (generated)
- Create test: `tests/InterviewCoach.IntegrationTests/Persistence/StudyExplainBackAttemptMigrationTests.cs`
- Modify tests: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs`, `ReviewCompletionMigrationTests.cs`, `GlossaryTermProgressMigrationTests.cs`

**Interfaces:**
- Produces: `StudyExplainBackAttempt { Guid UserId; Guid Id; Guid StudyLessonId; string PromptId; string Explanation; string CheckedKeyPoints = "[]"; int CheckedCount; int KeyPointCount; DateTimeOffset CreatedAt }` implementing `IUserOwned`; `AppDbContext.StudyExplainBackAttempts`.

- [ ] **Step 1: Write the failing tests.**
  - `StudyExplainBackAttemptMigrationTests` (`[Collection("api")]`, cleanup `DELETE FROM study_explain_back_attempts;` and `DELETE FROM review_completions;` in `InitializeAsync`/`DisposeAsync`):
    - `Table_has_expected_columns_checks_index_and_cascades`: columns sorted equal `checked_count, checked_key_points, created_at, explanation, id, key_point_count, prompt_id, study_lesson_id, user_id`; `ck_study_explain_back_attempts_counts` contains `key_point_count >= 2`, `key_point_count <= 5` (Postgres renders `BETWEEN` this way) and `checked_count <= key_point_count`; `ck_study_explain_back_attempts_explanation` contains `char_length(explanation)`; index `ix_study_explain_back_attempts_lesson_prompt_created_at` def contains `(study_lesson_id, prompt_id, created_at DESC, id DESC)`; `ix_study_explain_back_attempts_user_id` exists; FKs equal `study_explain_back_attempts->study_lessons:CASCADE` and `study_explain_back_attempts->users:CASCADE` (sorted); `ck_review_completions_source` contains `'explain_back'`.
    - `Check_constraints_reject_bad_rows`: inserting `KeyPointCount = 1`, `CheckedCount = 3` with `KeyPointCount = 2`, and `Explanation = ""` each throw `DbUpdateException` with `PostgresException.SqlState == "23514"`.
    - `Down_migration_removes_explain_back_completions_restores_source_check_and_drops_table`: copy the structure of `GlossaryTermProgressMigrationTests.Down_migration_removes_glossary_completions_restores_source_check_and_drops_table` with the new migration name, an `explain_back` completion (key `{guid}:e1`) and a `glossary` completion; after migrating to the previous migration assert the `explain_back` row is gone, the `glossary` row stays, the table is gone, the constraint lacks `'explain_back'` and contains `'glossary'`, and a new `explain_back` completion insert fails with `23514`; `finally` migrates back to latest.
  - Add `"study_explain_back_attempts"` to the sorted table list in `InitialMigrationTests.cs`.
  - Add an `'explain_back'` contains-assert next to the existing source asserts in `ReviewCompletionMigrationTests.Table_has_expected_columns_check_indexes_and_delete_rules` and in `GlossaryTermProgressMigrationTests.cs` (around lines 280–282). Match the variable each test already asserts on: in `GlossaryTermProgressMigrationTests` the constraint is an object, so assert on `check.Sql`.
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~MigrationTests"`. Expected: FAIL (table missing).
- [ ] **Step 3: Implement.** Entity; configuration (`ToTable("study_explain_back_attempts", table => { two HasCheckConstraint calls with the spec SQL })`, key, `Id` default `gen_random_uuid()`, `PromptId` max length 20, `CheckedKeyPoints` `jsonb` with default `'[]'::jsonb`, the descending index named in R1, FK to `StudyLesson` with cascade); `DbSet`; `ParentRelations` entry `(typeof(StudyExplainBackAttempt), nameof(StudyExplainBackAttempt.StudyLessonId), "study_lessons")` after the `StudyQuizAttempt` entry; source constraint in `ReviewCompletionConfiguration` gains `'explain_back'`. Then `dotnet tool restore && dotnet ef migrations add AddStudyExplainBackAttempts -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`. Edit the generated `Down` so it starts with `migrationBuilder.Sql("DELETE FROM review_completions WHERE source = 'explain_back';");` before the constraint is restored. Confirm the generated `user_id` FK and index exist (the model's user-owned convention adds them; compare with the glossary migration).
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 2: Review rules and contracts

**Covers:** R4
**Risk:** high — public API contract of the review queue.

**Files:**
- Modify: `src/InterviewCoach.Application/Progress/ReviewQueueRules.cs`, `src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs`, `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs` (counts constructor only: pass `0` for `ExplainBack` until Task 4)
- Test: `tests/InterviewCoach.UnitTests/Progress/ReviewQueueRulesTests.cs`

**Interfaces:**
- Produces: `ReviewQueueRules.SourceExplainBack = "explain_back"`; `ExplainBackKey(Guid lessonId, string promptId)`; `IsCanonicalExplainBackPromptId(string? promptId)`; six-list `SelectSession<T>(learningPlan, quizMiss, drill, prepBank, glossary, explainBack, int maxItems = MaxSessionItems)`; `ReviewSourceCounts(int LearningPlan, int QuizMiss, int Drill, int PrepBank, int Glossary, int ExplainBack, int Total)`; `ReviewItemView(..., ReviewPrepBankContentView? PrepBankContent = null, string? ExplainBackPromptId = null, ReviewExplainBackContentView? ExplainBackContent = null)`; `ReviewExplainBackContentView(string Prompt, IReadOnlyList<string> KeyPoints, string ModelAnswer)`.

- [ ] **Step 1: Write the failing tests** in `ReviewQueueRulesTests`:
  - `Explain_back_source_canonicalizes`: `CanonicalizeSource(" explain_back ") == "explain_back"`.
  - `Explain_back_prompt_id_rule`: true for `e1`, `e2`, `e10`; false for `null`, `""`, `e`, `e0`, `e01`, `q1`, `E1`, `e1a`, and `"e" + new string('1', 20)` (21 characters).
  - `Explain_back_key_canonicalizes`: `TryCanonicalizeItemKey("explain_back", "{UPPERCASE GUID}:e1", out key)` true and `key == "{lowercase guid}:e1"`; false for `"{guid}:q1"`, `"not-a-guid:e1"`, `"{guid}"`, `"{guid}:e1:extra"`.
  - `Session_round_robin_includes_explain_back_last`: lists of sizes 1,1,1,1,1,1 → 5 items, explain-back excluded; lists 0,0,0,0,1,3 with cap 5 → `[g1, x1, x2, x3]`; with only explain-back 7 items → 5 items.
  - Update the existing `new ReviewSourceCounts(1, 2, 3, 4, 5, 15)` call to `new ReviewSourceCounts(1, 2, 3, 4, 5, 0, 15)` (name it in the commit body).
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.UnitTests -v:q --filter "FullyQualifiedName~ReviewQueueRules"`. Expected: FAIL to compile.
- [ ] **Step 3: Implement** the members above. `IsValidItemKeySyntax` needs no change (two-segment keys already pass). `TryCanonicalizeItemKey` case `SourceExplainBack` mirrors `SourceQuizMiss` with `IsCanonicalExplainBackPromptId`.
- [ ] **Step 4: See it pass.** Same command, then `dotnet build -v:q`. Expected: PASS, build clean.

### Task 3: Save and list attempts

**Covers:** R2, R3
**Risk:** high — persists learner free text; concurrency in retention.

**Files:**
- Modify: `src/InterviewCoach.Application/Study/StudyContracts.cs`, `src/InterviewCoach.Infrastructure/Study/StudyService.cs`, `src/InterviewCoach.Api/Endpoints/StudyEndpoints.cs`
- Create test: `tests/InterviewCoach.IntegrationTests/Study/ExplainBackAttemptTests.cs`

**Interfaces:**
- Consumes: `StudyExplainBackAttempt`, `AppDbContext.StudyExplainBackAttempts` (Task 1); `ReviewQueueRules.IsCanonicalExplainBackPromptId` (Task 2).
- Produces: `StudyExplainBackAttemptInput(string? PromptId, string? Explanation, IReadOnlyList<int>? CheckedKeyPointIndexes)`; `StudyExplainBackAttemptView(Guid Id, string PromptId, string Explanation, IReadOnlyList<int> CheckedKeyPointIndexes, int CheckedCount, int KeyPointCount, DateTimeOffset CreatedAt)`; `StudyService.SaveExplainBackAttemptAsync(Guid lessonId, StudyExplainBackAttemptInput? input, CancellationToken ct) : Task<DocumentOutcome<StudyExplainBackAttemptView>>`; `StudyService.ListExplainBackAttemptsAsync(Guid lessonId, CancellationToken ct) : Task<DocumentOutcome<IReadOnlyList<StudyExplainBackAttemptView>>>`; `internal static IReadOnlyList<int> StudyService.ReadCheckedKeyPoints(string? json)`.

- [ ] **Step 1: Write the failing tests** in `ExplainBackAttemptTests` (`[Collection("api")]`, a `MutableTimeProvider` host like `ReviewQueueTests.HostWithClock`, seed workspace and lesson through `WithUserDbAsync` with `ExplainBack` JSON `[{"id":"e1","prompt":"Explain caching","keyPoints":["Stores results","Cuts latency","Needs invalidation"],"modelAnswer":"Caching keeps results.","citations":[]},{"id":"e2","prompt":"Explain queues","keyPoints":["Buffers work","Decouples services"],"modelAnswer":"Queues buffer work.","citations":[]}]`):
  - `Save_returns_201_with_view_and_location`: POST `{ promptId: " e1 ", explanation: "  It keeps results  ", checkedKeyPointIndexes: [2, 0] }` → 201, `Location` `/api/v1/study-lessons/{lessonId}/explain-back-attempts`, body `promptId` `e1`, `explanation` `It keeps results`, `checkedKeyPointIndexes` `[0,2]`, `checkedCount` 2, `keyPointCount` 3, `createdAt` = clock now.
  - `Save_collects_field_errors`: body `{ promptId: "e9", explanation: "   " }` → 400 with errors for `promptId` "Choose an Explain it back prompt." and `explanation` "Write your explanation first."; `checkedKeyPointIndexes` has no error (skipped when `promptId` invalid). Body `{ promptId: "e2", explanation: 2001 × "a", checkedKeyPointIndexes: [0, 0] }` → errors `explanation` "Keep your explanation to 2,000 characters or fewer." and `checkedKeyPointIndexes` "Choose key points from the list."; `[2]` for `e2` and `[-1]` also give the indexes error. Missing `checkedKeyPointIndexes` with a valid body → 201 with `[]`.
  - `Malformed_stored_prompts_give_400_not_500`: lesson `ExplainBack` `[{"id":"e123456789012345678901","prompt":"P","keyPoints":["A","B"],"modelAnswer":"M"},{"id":"e1","prompt":"P","keyPoints":["A"," "],"modelAnswer":"M"}]` → POST with each id → 400 `promptId`. Lesson `ExplainBack` `[]` → 400 `promptId`.
  - `Unknown_or_other_users_lesson_is_404`: random id → 404 `STUDY_LESSON_NOT_FOUND` for POST and GET; user B posting to user A's lesson → 404 and user A's list stays `[]`.
  - `Retention_keeps_newest_ten_per_prompt`: save 12 attempts for `e1` advancing the clock 1 minute each, and 1 for `e2` → DB has 10 `e1` rows and 1 `e2` row; GET returns 11 items newest first.
  - `Concurrent_saves_at_ten_both_succeed`: seed 10 `e1` rows directly with `CreatedAt` earlier than the clock; fire two POSTs with `Task.WhenAll` → both 201; both returned ids are still stored; GET returns at most 10 `e1` items; DB `e1` count is 10 or 11. (The race is timing-dependent; the `IQueryable` rule in Choices is the real guard.)
  - `List_reads_bad_checked_json_as_empty`: seed a row with `CheckedKeyPoints` `{"x":1}` and one with `["a"]` → GET returns `checkedKeyPointIndexes` `[]` and the stored counts.
  - `Save_writes_only_the_attempt`: snapshot counts of `ai_usage_ledger`, `study_learning_records`, `review_completions`, `learning_plan_items` and the lesson and workspace `UpdatedAt` before and after a save → unchanged except one new attempt row.
  - `Save_does_not_log_explanation`: use `tests/InterviewCoach.IntegrationTests/Infrastructure/CapturingLoggerProvider.cs` the way existing tests do; save an attempt with a unique marker in the explanation → no captured log message contains the marker.
  - `Saved_attempt_is_listed_from_a_new_client`: save with one signed-in client, then list with a second `HttpClient` for the same user (sign in again with the same email) → the attempt is present.
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~ExplainBackAttemptTests"`. Expected: FAIL (404 route).
- [ ] **Step 3: Implement** the contracts, the two service methods following R2/R3 and the Choices retention pattern (validate prompt as `ReadExplainBack(lesson.ExplainBack).FirstOrDefault(p => p.Id == trimmedId)` with `IsCanonicalExplainBackPromptId(p.Id)` and `p.KeyPoints.Count is >= 2 and <= 5`), and routes in `StudyEndpoints`: `lessons.MapPost("/{id:guid}/explain-back-attempts", SaveExplainBackAttempt).AddEndpointFilter<AntiforgerySetup.Filter>();` returning `TypedResults.Created($"/api/v1/study-lessons/{id}/explain-back-attempts", view)` and `lessons.MapGet("/{id:guid}/explain-back-attempts", ListExplainBackAttempts);`. List groups by prompt id in memory and keeps the newest 10 per prompt. No logging of the explanation.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 4: `explain_back` review items and completion

**Covers:** R5, R6
**Risk:** high — date-sensitive review scheduling.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Progress/ReviewQueueTests.cs`

**Interfaces:**
- Consumes: Task 1 entity, Task 2 rules and contracts, `StudyService.ReadExplainBack`, `StudyService.ResolveLinkAsync`.
- Produces: `private Task<IReadOnlyList<ReviewItemView>> BuildExplainBackItemsAsync(DateTimeOffset now, IReadOnlyDictionary<(string Source, string ItemKey), ReviewCompletion> completions, CancellationToken ct)`; `private Task<DocumentOutcome<ReviewCompletionView>> CompleteExplainBackAsync(string canonicalKey, DateTimeOffset now, CancellationToken ct)`.

- [ ] **Step 1: Write the failing tests** in `ReviewQueueTests` (add `DELETE FROM study_explain_back_attempts;` to `InitializeAsync` and `DisposeAsync`; add a helper `SeedExplainBackAttemptAsync(Guid userId, Guid lessonId, string promptId, int checkedCount, int keyPointCount, DateTimeOffset createdAt)` and an `explainBackJson` parameter on `SeedWorkspaceAndLessonAsync` defaulting to `"[]"`):
  - `Explain_back_weak_latest_attempt_is_due_immediately_with_content`: weak `e1` attempt at `Base`, clock `Base` → one item with `source` `explain_back`, `itemKey` `{lessonId}:e1`, `title` lesson title, `description` "Key points missed in your latest explanation.", `dueAt` `Base`, `studyWorkspaceId`, `studyLessonId`, `explainBackPromptId` `e1`, `explainBackContent` with the prompt, key points and model answer; `counts.explainBack` 1 and included in `counts.total`.
  - `Explain_back_strong_latest_attempt_is_not_due`: weak then strong (newer) attempt → no item.
  - `Explain_back_completion_suppresses_for_two_days_and_newer_weak_attempt_redues`: complete at `Base` → `nextReviewAt` `Base + WeakReviewInterval`; complete again at `Base + 1 hour` → same `completedAt` and `nextReviewAt` as the first response (suppressed item returns the existing completion unchanged); GET at `Base + 1 day` → no item; GET at `nextReviewAt` → item; complete again, then add a weak attempt with `createdAt` 1 minute after that `completedAt` → item due immediately.
  - `Explain_back_stale_prompts_are_skipped`: attempts for `e9` (not in lesson) and for a prompt with 1 key point in stored JSON → no item.
  - `Explain_back_completion_404s`: missing lesson, unknown prompt, a prompt with only 1 key point in stored JSON (with a weak attempt stored), no attempt, strong latest attempt → `REVIEW_ITEM_NOT_FOUND`; `"{guid}:q1"` → 400 itemKey.
  - `Explain_back_counts_and_cap_round_robin`: one quiz miss and six weak explain-back prompts (three lessons × two prompts) → `items.Count` 5, first item `quiz_miss`, `counts.explainBack` 6.
  - Update any existing exact `counts` JSON assertions to include `explainBack` (name them in the commit body).
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~ReviewQueueTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** both methods following `BuildQuizMissItemsAsync` and `CompleteQuizMissAsync` (latest attempt per lesson and prompt via a correlated subquery or grouping, R5 skip and suppression rules, ordering `DueAt`, lesson id string, prompt id). Wire `GetAsync` to the six-list `SelectSession` and real counts; add the `SourceExplainBack` case in `CompleteAsync` before the `_` default.
- [ ] **Step 4: See it pass.** Same command, then `dotnet test tests/InterviewCoach.UnitTests -v:q --filter "FullyQualifiedName~ReviewQueue"`. Expected: PASS.

### Task 5: Lifecycle coverage

**Covers:** R7
**Risk:** high — export, deletion, reset and replay of persisted user data.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`, `scripts/replay-tombstones.test.mjs`
- Test: `tests/InterviewCoach.IntegrationTests/Study/ExplainBackAttemptTests.cs`, `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`

- [ ] **Step 1: Write the failing tests.**
  - `ExplainBackAttemptTests.Export_contains_attempts_after_quiz_attempts_and_is_isolated`: user A saves one attempt; `/api/v1/account/export` text contains `"studyExplainBackAttempts"` after `"studyQuizAttempts"` and the explanation text; user B's export does not contain user A's text.
  - `ExplainBackAttemptTests.Workspace_delete_removes_attempts`: save, `DELETE /api/v1/study-workspaces/{id}` → zero rows for that lesson.
  - `ExplainBackAttemptTests.Delete_all_data_removes_attempts_and_keeps_other_user`: follow `AllDataDeletionTests` for the recent-sign-in requirement and request shape; user A's rows go to zero, user B's row stays.
  - `ExplainBackAttemptTests.Account_delete_removes_attempts_and_keeps_other_user`: follow `GlossaryProgressTests.Account_delete_removes_glossary_progress_and_preserves_other_user`.
  - `TestResetEndpointTests.Reset_returns_204_twice_and_clears_mutable_state`: seed one attempt with the other mutable rows and assert `study_explain_back_attempts` count 0 after reset.
  - `scripts/replay-tombstones.test.mjs`: insert `` `DELETE FROM study_workspaces WHERE user_id = '${legacy}';` `` into `deleteOrder` between the `learning_recommendations` and `interview_drill_progress` entries.
- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~ExplainBackAttemptTests|FullyQualifiedName~TestResetEndpointTests"` and `node --test scripts/replay-tombstones.test.mjs`. Expected: the export test FAILS; deletion, reset and replay tests may already pass through cascades (they are regression guards).
- [ ] **Step 3: Implement** in `AccountExportService`: `var explainBackAttempts = await db.StudyExplainBackAttempts.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);` and `studyExplainBackAttempts = explainBackAttempts,` immediately after `studyQuizAttempts = quizAttempts,`.
- [ ] **Step 4: See it pass.** Same commands. Expected: PASS.

### Task 6: Web save and history in `StudyExplainBack`

**Covers:** R8
**Files:**
- Modify: `web/src/lib/study/types.ts`, `web/src/components/study/study-explain-back.tsx`, `web/src/components/study/study-workspace.tsx`
- Test: `web/src/components/study/study-explain-back.test.tsx`, `web/src/components/study/study-workspace.test.tsx`

**Interfaces:**
- Produces: `StudyExplainBackAttemptView = { id: string; promptId: string; explanation: string; checkedKeyPointIndexes: number[]; checkedCount: number; keyPointCount: number; createdAt: string }`; `StudyExplainBack({ workspaceId, lessonId, lessonNumber, prompts, onSaved })`.

- [ ] **Step 1: Write the failing tests** in `study-explain-back.test.tsx` (pass `lessonId="lesson-1"` in every existing render; in existing tests mock the mount GET first with `[]` and update call-order, call-count and single-status assertions; scope the two URL assertions near line 445 to calls whose init has `method: "POST"`):
  - `loads_history_once_and_groups_by_prompt`: GET `/api/v1/study-lessons/lesson-1/explain-back-attempts` called once; `Past attempts (2)` for prompt 1 and `Past attempts (1)` for prompt 2; an attempt with `promptId` `e9` is ignored; non-array response → no history buttons, no crash.
  - `shows_loading_status_then_history`: deferred GET shows status "Loading past attempts…".
  - `ignores_late_response_for_previous_lesson`: rerender with `lessonId="lesson-2"` before the first GET resolves → only lesson-2 data shows.
  - `save_attempt_visible_only_while_revealed_and_disabled_rules`: button absent before reveal and after hiding; disabled for blank text; enabled after typing.
  - `saves_attempt_with_checked_indexes_and_prepends_history`: type, reveal, check key point 2 then 1, click → POST body `{ promptId: "e1", explanation: "<trimmed>", checkedKeyPointIndexes: [0, 1] }`; status "Attempt saved."; `onSaved` not called; `Past attempts (1)`; button disabled until text or a check changes; status clears on change.
  - `late_list_merges_with_saved_attempt`: deferred GET, save resolves first, then GET resolves with another attempt → both shown, newest first, at most 10.
  - `save_failure_shows_alert_and_allows_retry`: rejected POST → alert "Couldn't save your attempt. Try again." (or the `userMessage` text); button enabled; second click succeeds.
  - `history_toggle_lists_attempts_with_copy`: toggle has `aria-expanded` and name `Past attempts (1) for Lesson 3, prompt 1`; list shows the Manila date from `formatManilaDate`, `2 of 3 key points checked`, the explanation, and "Self-checked practice. This is not a mastery score."
  - `load_failure_shows_retry`: rejected GET → alert "Couldn't load past attempts."; saving an attempt while the error shows still succeeds ("Attempt saved."); `Retry loading past attempts for Lesson 3` refetches and merges.
  - `remount_shows_saved_history`: save an attempt, unmount, render again with the GET returning that attempt → `Past attempts (1)` and the explanation in the opened history (reload case).
  - `learning_record_save_unchanged`: existing learning-record flow still posts to `/learning-records` and shows "Saved as learning record." without calling the attempts POST.
  - In `study-workspace.test.tsx`, update the assertions at the lesson-with-`e1` tests (around lines 739 and 779–806) for the mount GET (mock it first, shift `toHaveBeenNthCalledWith` indexes, query statuses by name). Name the updates in the commit body.
- [ ] **Step 2: See it fail.** Run `npx vitest run src/components/study/study-explain-back.test.tsx src/components/study/study-workspace.test.tsx` from `web/`. Expected: FAIL.
- [ ] **Step 3: Implement** the type, the `lessonId` prop passed from `study-workspace.tsx` as `lesson.id`, one list fetch in `StudyExplainBack` (declare new hooks above the existing early `return` near line 84; key the effect on `lessonId` and a boolean "has valid prompts", not on the `validPrompts` array, which is new each render) (state passed to each `ExplainBackPrompt`), and the per-prompt attempt-save state separate from the learning-record state, per R8.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 7: Web Today's Review source

**Covers:** R9
**Files:**
- Modify: `web/src/lib/review/types.ts`, `web/src/components/review/review-queue-board.tsx`, `web/src/components/review/review-recall-card.tsx`
- Test: `web/src/lib/review/types.test.ts`, `web/src/components/review/review-queue-board.test.tsx`, `web/src/components/review/review-recall-card.test.tsx`

- [ ] **Step 1: Write the failing tests.**
  - `types.test.ts`: normalized counts include `explainBack` (`toCount`, total includes it); summary `1 explanation` / `3 explanations`; source label `Explain it back`; `formatReviewDueLabel({ source: "explain_back", dueAt })` → `Explained {date}`. Update existing exact `counts` `toEqual` objects to include `explainBack: 0` (name them in the commit body).
  - `review-queue-board.test.tsx`: two `explain_back` items from one lesson (`e1`, `e2`) get distinct `Mark reviewed …` and `Open lesson …` names; `Open lesson` href `/study/{workspaceId}#study-lesson-{lessonId}`.
  - `review-recall-card.test.tsx`: valid content → after `Practice question`, the prompt shows and `Reveal key points {ariaSuffix}` toggles the key-point list and the model answer; blank key points dropped; six key points → only the first 5 shown; fewer than 2 valid key points, blank prompt, blank model answer or missing ids → renders nothing; no `apiFetch` call.
- [ ] **Step 2: See it fail.** Run `npx vitest run src/lib/review src/components/review` from `web/`. Expected: FAIL.
- [ ] **Step 3: Implement** per R9: types and normalization, `itemAriaSuffix` appends `explainBackPromptId`, the `Open lesson` branch for `explain_back`, and an `ExplainBackRecall` branch in `ReviewRecallCard` inside the existing outer practice toggle.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 8: Docs and gates

**Covers:** R11, R12
**Files:**
- Modify: `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/PRODUCT_SPEC.md`, `docs/SECURITY_PRIVACY.md`

- [ ] **Step 1: Update docs.** `API_SPEC.md`: add the two Study routes (request, 201/400/404, view shape, newest 10 per prompt) next to `/study-lessons/{id}/quiz-attempts`; add `explain_back` to the review sources, `counts.explainBack`, `explainBackPromptId`, `explainBackContent`, the due and completion rules. `DATABASE_SCHEMA.md`: schema version `2.9` → `2.10`, add the table to the Guided study row and a description bullet with constraints, index, cascades and retention; widen the `review_completions` source list. `schema.sql`: `CREATE TABLE study_explain_back_attempts` with constraints and FKs, both indexes, and the widened `ck_review_completions_source`. `PRODUCT_SPEC.md`: Explain it back save and history copy, and the Today's Review source. `SECURITY_PRIVACY.md`: stored learner explanations, never logged, newest 10 per prompt, export, deletion and rollback data loss. State deploy order migration → API → web, and rollback order web → API → `Down` (deletes attempts and `explain_back` completions).
- [ ] **Step 2: Run all gates** from Global Constraints. Expected: all PASS. Report each result and the exact `DECISION_LOG.md`, `GLOSSARY.md` (`Explain It Back`, `Today's Review` sources) and handoff text the integrator must add.
