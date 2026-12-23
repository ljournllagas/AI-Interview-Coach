# Persisted Explain It Back Attempts and Recall Review (R3-5)

**Tier:** Full · **Status:** approved · **Branch:** feat/r3-explain-back-persistence (from feat/learning-round-3)

**Goal:** A learner who answers an Explain it back prompt today loses the explanation and the checked key points on reload. Only a manual "Save as learning record" keeps a note. The learner cannot see whether explanations improve, and weak explanations never come back for review. After this change, the learner saves a self-checked attempt per prompt, sees past attempts under the prompt on any device, and a prompt whose latest attempt missed key points becomes due in Today's Review. Success: attempts persist per user, appear newest first under the prompt, a weak prompt is due in Today's Review as soon as the weak attempt is saved and, after `Mark reviewed`, again 2 days later (the `quiz_miss` rule), and nothing changes mastery, Proficiency or AI use.

Product and domain context: `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` §3 R3-5 and §4; `GLOSSARY.md` (`Guided Study Lesson`, `Explain It Back`, `Today's Review`, `Review Completion`); `docs/DECISION_LOG.md` D-101 (review queue), D-112 (Explain it back); `docs/API_SPEC.md` Study and Review sections.

**Risk (REQUIRES-HUMAN):** new table and migration that stores learner free text; widened `ck_review_completions_source`; date-sensitive review scheduling; account export, deletion, test reset and backup replay coverage.

**Autonomy note:** The owner ran this work autonomously and pre-approved recommended answers. The orchestrator made every Decision below, so each one is tagged `(default)`.

## Terms

- **Explain-back attempt:** one saved, self-checked answer to one Explain it back prompt: the learner's explanation, the key points the learner checked, the prompt's key-point count, and the save time.
- **Weak explain-back prompt:** a prompt whose latest explain-back attempt has fewer checked key points than the prompt's key-point count.

## Requirements

**R1 — Table and migration.**
- New domain entity `StudyExplainBackAttempt : IUserOwned` in `src/InterviewCoach.Domain/Study/` with `UserId`, `Id`, `StudyLessonId`, `PromptId` (string), `Explanation` (string), `CheckedKeyPoints` (string, JSON array of integers), `CheckedCount` (int), `KeyPointCount` (int), `CreatedAt`.
- Table `study_explain_back_attempts`: `id uuid` default `gen_random_uuid()`, `user_id uuid` FK `users(id)` ON DELETE CASCADE with index, `study_lesson_id uuid` FK `study_lessons(id)` ON DELETE CASCADE, `prompt_id varchar(20)`, `explanation text`, `checked_key_points jsonb not null default '[]'::jsonb`, `checked_count int`, `key_point_count int`, `created_at timestamptz`.
- Check constraint `ck_study_explain_back_attempts_counts`: `key_point_count BETWEEN 2 AND 5 AND checked_count >= 0 AND checked_count <= key_point_count`.
- Check constraint `ck_study_explain_back_attempts_explanation`: `char_length(explanation) BETWEEN 1 AND 2000`.
- Index `ix_study_explain_back_attempts_lesson_prompt_created_at` on `(study_lesson_id, prompt_id, created_at DESC, id DESC)`.
- Register the entity in the `AppDbContext` `ParentRelations` array as `(typeof(StudyExplainBackAttempt), nameof(StudyExplainBackAttempt.StudyLessonId), "study_lessons")`, next to `StudyQuizAttempt`.
- Add `DbSet<StudyExplainBackAttempt> StudyExplainBackAttempts` to `AppDbContext` and `StudyExplainBackAttemptConfiguration` in `Persistence/Configurations/`.
- Change the source check constraint in `ReviewCompletionConfiguration.cs` so the EF tool generates the constraint change.
- Migration `AddStudyExplainBackAttempts` (generated with the EF tool, snapshot updated) also drops and re-adds `ck_review_completions_source` as `source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back')`.
- `Down` runs `DELETE FROM review_completions WHERE source = 'explain_back';`, restores the five-value constraint, and drops the table.

**R2 — Save an attempt.**
- `POST /api/v1/study-lessons/{id:guid}/explain-back-attempts`, authenticated, with the antiforgery filter like the other Study lesson POSTs.
- Request `StudyExplainBackAttemptInput(string? PromptId, string? Explanation, IReadOnlyList<int>? CheckedKeyPointIndexes)`.
- Order of checks: lesson not visible to the user → `404 STUDY_LESSON_NOT_FOUND`. Then one `400` ValidationProblem that collects every field error:
  - `promptId`: trimmed value must equal the `Id` of one prompt returned by `StudyService.ReadExplainBack(lesson.ExplainBack)`, that `Id` must pass `ReviewQueueRules.IsCanonicalExplainBackPromptId` (R4), and that prompt must have 2 to 5 key points; else "Choose an Explain it back prompt." This keeps malformed stored prompts a 400, never a 500.
  - `explanation`: trimmed; empty or missing → "Write your explanation first."; trimmed length over 2,000 characters → "Keep your explanation to 2,000 characters or fewer."
  - `checkedKeyPointIndexes`: missing means `[]`; each index must be `>= 0` and `<` the matched prompt's key-point count, with no duplicates; else "Choose key points from the list." Skip this check when `promptId` is invalid.
- On success, insert one row: trimmed explanation, indexes sorted ascending as a JSON array, `CheckedCount` = index count, `KeyPointCount` = matched prompt's key-point count, `CreatedAt` = `TimeProvider` now. Return `201 Created` with `StudyExplainBackAttemptView` and `Location: /api/v1/study-lessons/{id}/explain-back-attempts`.
- Retention: in one database transaction, insert the row with `SaveChangesAsync`, then run one set-based `ExecuteDeleteAsync` that deletes this user's attempts for the same lesson and prompt that are not among the newest 10 (order `CreatedAt DESC, Id DESC`), then commit. No tracked `Remove` calls. Two concurrent saves both insert; each set-based delete is safe to run twice. Under READ COMMITTED a concurrent pair can leave 11 rows until the next save for that prompt; that is acceptable because R3 returns at most 10 per prompt.
- The explanation text is never written to logs.
- Each save creates a new row. A save never edits or deletes an earlier attempt except by the retention rule.
- No AI call, no ledger row, no change to `study_lessons`, the workspace `updatedAt`, learning records, mastery, Proficiency, learning plan or review completions.

**R3 — List attempts.**
- `GET /api/v1/study-lessons/{id:guid}/explain-back-attempts`, authenticated. Lesson not visible → `404 STUDY_LESSON_NOT_FOUND`.
- Returns `StudyExplainBackAttemptView[]` for all prompts of the lesson, at most the newest 10 per prompt, newest first overall (`CreatedAt DESC, Id DESC`); `[]` when none.
- `StudyExplainBackAttemptView(Guid Id, string PromptId, string Explanation, IReadOnlyList<int> CheckedKeyPointIndexes, int CheckedCount, int KeyPointCount, DateTimeOffset CreatedAt)`.
- A `checked_key_points` value that is not an array of integers reads as `[]` (no exception); counts come from the columns.

**R4 — Review source `explain_back`.**
- `ReviewQueueRules`: add `SourceExplainBack = "explain_back"`; `CanonicalizeSource` accepts it; `ExplainBackKey(Guid lessonId, string promptId)` returns `{lessonId lowercase D}:{promptId}`; `IsCanonicalExplainBackPromptId` accepts at most 20 characters: `e` followed by a digit `1`–`9` and then only digits (same shape rule as `IsCanonicalQuestionId` with `e`); `TryCanonicalizeItemKey` handles the new source like `quiz_miss` with that prompt-id rule.
- `SelectSession` gains an `explainBack` list after `glossary`; round-robin order is learning plan, quiz miss, drill, Prep Bank, glossary, explain back; cap stays `MaxSessionItems` (5). Keep the existing overloads working by passing an empty list.
- `ReviewSourceCounts` gains `int ExplainBack` before `Total`; `Total` includes it.
- `ReviewItemView` gains trailing optional `string? ExplainBackPromptId = null` and `ReviewExplainBackContentView? ExplainBackContent = null`, with `ReviewExplainBackContentView(string Prompt, IReadOnlyList<string> KeyPoints, string ModelAnswer)`.

**R5 — Due rule and queue items.**
- For each (lesson, prompt) with at least one attempt, take the latest attempt (`CreatedAt DESC, Id DESC`). It is due immediately when `CheckedCount < KeyPointCount`. After `Mark reviewed` it is suppressed until `NextReviewAt` (2 days later), then due again while the latest attempt is still weak.
- Skip it when the lesson is gone, the prompt id is not canonical, or the prompt id is not among `ReadExplainBack(lesson.ExplainBack)` prompts with 2 to 5 key points.
- Suppress it with `ReviewQueueRules.IsFixedIntervalSuppressed(completion.CompletedAt, latestAttempt.CreatedAt, completion.NextReviewAt, now)`, using the `explain_back` completion for its key.
- Item fields: `Source` `explain_back`, `ItemKey` from `ExplainBackKey`, profile and competency link resolved from the workspace like `quiz_miss`, `Title` = lesson title, `Description` = "Key points missed in your latest explanation.", `DueAt` = latest attempt `CreatedAt`, `StudyWorkspaceId`, `StudyLessonId`, `ExplainBackPromptId`, and `ExplainBackContent` from the stored prompt.
- Order: `DueAt` ascending, then lesson id string ordinal, then prompt id ordinal.

**R6 — Complete an `explain_back` review item.**
- `POST /api/v1/review/complete` with `source: "explain_back"` follows the `quiz_miss` pattern: invalid key → existing 400 itemKey error; lesson missing, prompt not in the lesson or with fewer than 2 key points, no attempt, or latest attempt not weak → `404 REVIEW_ITEM_NOT_FOUND`.
- When suppressed already, return the existing completion unchanged. Else upsert with `NextReviewAt = now + ReviewQueueRules.WeakReviewInterval`.
- Completion changes timing only. It never edits attempts, mastery, Proficiency or the learning plan.

**R7 — Lifecycle.**
- `AccountExportService` exports `studyExplainBackAttempts` (all columns, ordered by `CreatedAt`) immediately after `studyQuizAttempts`.
- Workspace delete, `DELETE /data` and account deletion remove attempts through the `study_lessons` and `users` cascades; `TestResetEndpoints` `TRUNCATE … study_workspaces … CASCADE` and `scripts/replay-tombstones.mjs` (`DELETE FROM study_workspaces`) cover them through the same cascades. Integration tests must prove workspace delete, `DELETE /data`, account deletion and test reset each leave zero attempt rows. Deleting a workspace leaves orphan `explain_back` rows in `review_completions`, as other sources do (D-101); they match no item and are harmless.
- `scripts/replay-tombstones.test.mjs` inserts `` `DELETE FROM study_workspaces WHERE user_id = '${legacy}';` `` into its `deleteOrder` array between the `learning_recommendations` and `interview_drill_progress` entries. This matches the script, where `study_workspaces` follows `learning_plan_items`, which the array does not list. No new script statement is needed; the script test checks SQL text only, not rows.

**R8 — Web: save and history in `StudyExplainBack`.**
- Types in `web/src/lib/study/types.ts`: `StudyExplainBackAttemptView` matching R3 in camelCase.
- `StudyExplainBack` gains a required `lessonId: string` prop; `study-workspace.tsx` passes `lesson.id`.
- On mount and when `lessonId` changes, fetch the list once per lesson with `apiFetch` (one GET per lesson that has valid prompts; lessons without prompts render `null` and send nothing). A non-array response counts as `[]`. Group by `promptId`; ignore attempts whose prompt id is not shown. Ignore a late response for a previous `lessonId`.
- While the list loads, show `role="status"` "Loading past attempts…" under the prompts. When a list response arrives, merge it with attempts saved in this session by `id` (no saved attempt disappears), sort newest first, and keep at most 10 per prompt. `Retry` uses the same merge.
- Under each prompt, while the key points are revealed (`revealed` is true), show a `Save attempt` button; hiding the key points hides it (`min-h-11`, accessible name `Save attempt for Lesson {n}, prompt {i}`). It is disabled when the trimmed explanation is empty, a save is in progress, or the trimmed explanation and sorted checked indexes equal the last successfully saved pair for that prompt. It shows `Saving…` while pending.
- The attempt save has its own pending, error, status and last-saved-pair state, separate from the learning-record save, and it does not call `onSaved`. Save posts `{ promptId, explanation, checkedKeyPointIndexes }` with the checked indexes. On success: prepend the returned attempt to that prompt's history (trim to 10), show `role="status"` "Attempt saved.", keep the explanation and checks as they are. "Attempt saved." clears when the explanation or a check changes. On failure: `role="alert"` with `userMessage(error, "Couldn't save your attempt. Try again.")`; the button stays enabled for retry.
- History per prompt: a toggle button `Past attempts ({count})` with `aria-expanded` and accessible name `Past attempts ({count}) for Lesson {n}, prompt {i}`, shown only when count > 0. Expanded list, newest first: Manila date via the existing date helper, `{checked} of {total} key points checked`, and the explanation as plain text. Under the list: "Self-checked practice. This is not a mastery score."
- List load failure shows `role="alert"` "Couldn't load past attempts." with a `Retry` button (accessible name `Retry loading past attempts for Lesson {n}`); saving still works.
- "Save as learning record" keeps its current behaviour and copy.

**R9 — Web: Today's Review.**
- `web/src/lib/review/types.ts`: `ReviewSourceCounts.explainBack?: number`, normalized with `toCount`, included in the total; summary text adds "1 explanation" / "{n} explanations"; source label `Explain it back`; `ReviewItemView` gains optional `explainBackPromptId` and `explainBackContent`; `formatReviewDueLabel` returns `Explained {date}` for `explain_back`.
- `review-queue-board.tsx`: `itemAriaSuffix` appends `explainBackPromptId` when present (like `quizQuestionId`), so two prompts from one lesson get distinct names. For `explain_back` items with workspace and lesson ids, show an `Open lesson` link to `/study/{workspaceId}#study-lesson-{lessonId}` like `quiz_miss`.
- `review-recall-card.tsx`: for `explain_back` items, keep the existing outer `Practice question`/`Hide practice` toggle (D-110). Inside it show the prompt, then a `Reveal key points`/`Hide key points` toggle (`aria-expanded`, accessible name `{Reveal|Hide} key points {ariaSuffix}`), and when revealed the key points as a list and the model answer through `MarkdownView`. Valid content means a trimmed non-empty prompt and model answer and 2 to 5 trimmed non-empty key points (blank points dropped first, extras beyond 5 dropped); lesson id and prompt id must be non-empty. Invalid or missing content renders nothing. No writes from the card.
- `Mark reviewed` uses the existing completion flow unchanged.

**R10 — Tests.**
- Unit: `ReviewQueueRulesTests` for source, key canonicalization, prompt-id rule and six-list round-robin.
- Integration: save validation (each error, error collection, unknown lesson 404, other user's lesson 404), success shape, retention at 10, list order, malformed JSON read, two-user isolation, no AI/ledger/lesson/workspace writes; review due/not-due/suppression/re-due after a newer weak attempt/strong latest attempt not due/stale prompt skipped/counts/cap; completion 404 cases and upsert; lifecycle zero-row checks (workspace delete, `DELETE /data`, account deletion, test reset); persistence across requests (save, then list with a new client); export contains the rows; migration test asserting table, constraints, index, FKs, widened source constraint, and an isolated `Down` that removes `explain_back` completions and restores the five-value constraint. Add an `'explain_back'` assert next to the existing source-constraint asserts in `GlossaryTermProgressMigrationTests.cs` and `ReviewCompletionMigrationTests.cs`, add `study_explain_back_attempts` to the table list in `InitialMigrationTests.cs`, and the `new ReviewSourceCounts(...)` call in `ReviewQueueRulesTests.cs`.
- Web: `study-explain-back.test.tsx` for loading state, grouping, late-response guard, merge of a late list with a saved attempt, remount shows history (reload), save success/failure/retry, disabled states including the saved-pair guard and hidden while key points are hidden, status clearing, history toggle and copy, load-failure retry, learning-record save unchanged; update the existing call-order, call-count and single-status assertions in `study-workspace.test.tsx` and `study-explain-back.test.tsx` to account for the mount GET (mock it first, and query statuses by name); in `study-explain-back.test.tsx` the two URL assertions that every call targets `learning-records` and no call matches `/quiz-|attempts|review/` apply only to calls with `method: "POST"`, so they still prove the learning-record save never posts elsewhere; pass `lessonId` in every existing `StudyExplainBack` render; do not drop any assertion; review types, board and recall-card tests for the new source.

**R11 — Docs.**
- `docs/API_SPEC.md` (two Study routes, review source, counts, item fields), `docs/DATABASE_SCHEMA.md` (schema version 2.9 → 2.10, table, constraints, index, widened source constraint) and `docs/database/schema.sql`, `docs/PRODUCT_SPEC.md` (Study Explain it back and Today's Review), `docs/SECURITY_PRIVACY.md` (stored learner explanations, never logged, export and deletion).
- The integrator updates `DECISION_LOG.md`, `GLOSSARY.md` and the handoff table; the implementer lists the exact text needed. `GLOSSARY.md` `Explain It Back` currently says attempts are client-side only and never review evidence; that text must change.

**R12 — Deploy order.** Migration, then API, then web, in one release. Rollback order: web, then API, then run `Down`. `Down` permanently deletes every saved explain-back attempt and every `explain_back` review completion (REQUIRES-HUMAN). A web build without this change shows the raw source label for `explain_back` items and no recall card; it does not crash.

## Decisions

- Store one row per saved attempt, keyed by lesson id and prompt id. (default) Lessons are immutable after generation, so `e1`/`e2` are stable.
- Save only on the explicit `Save attempt` action, after reveal. (default) Checks only make sense after the key points are visible, and explicit saves avoid writing half-typed text.
- The textarea starts empty on reload; history shows past text. (default) Retrieval practice works best from memory, and history covers "persist across reloads".
- Weak means fewer checked key points than the total. (default) It uses data the learner already gives; no extra rating control.
- Keep the newest 10 attempts per prompt. (default) Bounded retention for free text, enough to show improvement.
- No per-attempt delete. (default) Workspace delete and `DELETE /data` already remove the data; smallest change.
- Review recall card is read-only (prompt, reveal key points and model answer); new attempts are written in the lesson via `Open lesson`. (default) Keeps one write path.
- No consent change. (default) No AI call; storing learner text matches learning records, which need no AI consent.

## Out of scope

- Learning activity timeline counts for explain-back attempts.
- Editing or deleting single attempts.
- Restoring an unsaved draft after reload.
- Any AI grading of explanations.
- Mastery, Proficiency or learning-plan effects.
- Playwright e2e for this flow. (default) E2E has no way to create a Study lesson without a live AI provider; integration tests cover save-then-list across requests and component tests cover remount.

## States

- Legacy lessons with `[]` or malformed `explain_back`: no prompts, the component returns `null` as today and sends no GET; a save returns 400 `promptId`.
- Lesson deleted while the page is open: save and list return 404; a save shows `userMessage(error, "Couldn't save your attempt. Try again.")`; the list shows "Couldn't load past attempts." with `Retry`.
- Concurrent saves from two tabs: both rows are inserted; 11 rows can remain until the next save for that prompt; the list shows at most 10.
- Review: a strong newer attempt removes the item; a weak newer attempt after a completion makes it due again (`completedAt < latest attempt`).
- Dates use Asia/Manila only for display and `today`, as the existing queue does.
