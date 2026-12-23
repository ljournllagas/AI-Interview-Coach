# Persisted Explain It Back Attempts and Recall Review (R3-5)

**Tier:** Full · **Status:** draft · **Branch:** feat/r3-explain-back-persistence (from feat/learning-round-3)

**Goal:** A learner who answers an Explain it back prompt today loses the explanation and the checked key points on reload. Only a manual "Save as learning record" keeps a note. The learner cannot see whether explanations improve, and weak explanations never come back for review. After this change, the learner saves a self-checked attempt per prompt, sees past attempts under the prompt on any device, and a prompt whose latest attempt missed key points becomes due in Today's Review. Success: attempts persist per user, appear newest first under the prompt, weak prompts appear in Today's Review on the fixed 2-day weak interval, and nothing changes mastery, Proficiency or AI use.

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
- Register the entity in the `AppDbContext` owned-parent list as `(typeof(StudyExplainBackAttempt), nameof(StudyExplainBackAttempt.StudyLessonId), "study_lessons")`, next to `StudyQuizAttempt`.
- Migration `AddStudyExplainBackAttempts` (generated with the EF tool, snapshot updated) also drops and re-adds `ck_review_completions_source` as `source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back')`.
- `Down` runs `DELETE FROM review_completions WHERE source = 'explain_back';`, restores the five-value constraint, and drops the table.

**R2 — Save an attempt.**
- `POST /api/v1/study-lessons/{id:guid}/explain-back-attempts`, authenticated, with the antiforgery filter like the other Study lesson POSTs.
- Request `StudyExplainBackAttemptInput(string? PromptId, string? Explanation, IReadOnlyList<int>? CheckedKeyPointIndexes)`.
- Order of checks: lesson not visible to the user → `404 STUDY_LESSON_NOT_FOUND`. Then one `400` ValidationProblem that collects every field error:
  - `promptId`: trimmed value must equal the `Id` of one prompt returned by `StudyService.ReadExplainBack(lesson.ExplainBack)`; else "Choose an Explain it back prompt."
  - `explanation`: trimmed; empty or missing → "Write your explanation first."; longer than 2,000 characters → "Keep your explanation to 2,000 characters or fewer."
  - `checkedKeyPointIndexes`: missing means `[]`; each index must be `>= 0` and `<` the matched prompt's key-point count, with no duplicates; else "Choose key points from the list." Skip this check when `promptId` is invalid.
- On success, insert one row: trimmed explanation, indexes sorted ascending as a JSON array, `CheckedCount` = index count, `KeyPointCount` = matched prompt's key-point count, `CreatedAt` = `TimeProvider` now. Return `201 Created` with `StudyExplainBackAttemptView` and `Location: /api/v1/study-lessons/{id}/explain-back-attempts`.
- Retention: in the same `SaveChangesAsync`, delete this user's attempts for the same lesson and prompt beyond the newest 10 (order `CreatedAt DESC, Id DESC`).
- Each save creates a new row. A save never edits or deletes an earlier attempt except by the retention rule.
- No AI call, no ledger row, no change to `study_lessons`, the workspace `updatedAt`, learning records, mastery, Proficiency, learning plan or review completions.

**R3 — List attempts.**
- `GET /api/v1/study-lessons/{id:guid}/explain-back-attempts`, authenticated. Lesson not visible → `404 STUDY_LESSON_NOT_FOUND`.
- Returns `StudyExplainBackAttemptView[]` for all prompts of the lesson, newest first (`CreatedAt DESC, Id DESC`); `[]` when none.
- `StudyExplainBackAttemptView(Guid Id, string PromptId, string Explanation, IReadOnlyList<int> CheckedKeyPointIndexes, int CheckedCount, int KeyPointCount, DateTimeOffset CreatedAt)`.
- Malformed stored `checked_key_points` JSON reads as `[]` (no exception); counts come from the columns.

**R4 — Review source `explain_back`.**
- `ReviewQueueRules`: add `SourceExplainBack = "explain_back"`; `CanonicalizeSource` accepts it; `ExplainBackKey(Guid lessonId, string promptId)` returns `{lessonId lowercase D}:{promptId}`; `IsCanonicalExplainBackPromptId` accepts `e` followed by a digit `1`–`9` and then only digits (same shape rule as `IsCanonicalQuestionId` with `e`); `TryCanonicalizeItemKey` handles the new source like `quiz_miss` with that prompt-id rule.
- `SelectSession` gains an `explainBack` list after `glossary`; round-robin order is learning plan, quiz miss, drill, Prep Bank, glossary, explain back; cap stays `MaxSessionItems` (5). Keep the existing overloads working by passing an empty list.
- `ReviewSourceCounts` gains `int ExplainBack` before `Total`; `Total` includes it.
- `ReviewItemView` gains trailing optional `string? ExplainBackPromptId = null` and `ReviewExplainBackContentView? ExplainBackContent = null`, with `ReviewExplainBackContentView(string Prompt, IReadOnlyList<string> KeyPoints, string ModelAnswer)`.

**R5 — Due rule and queue items.**
- For each (lesson, prompt) with at least one attempt, take the latest attempt (`CreatedAt DESC, Id DESC`). It is due when `CheckedCount < KeyPointCount`.
- Skip it when the lesson is gone, the prompt id is not canonical, or the prompt id is not among `ReadExplainBack(lesson.ExplainBack)`.
- Suppress it with `ReviewQueueRules.IsFixedIntervalSuppressed(completion.CompletedAt, latestAttempt.CreatedAt, completion.NextReviewAt, now)`, using the `explain_back` completion for its key.
- Item fields: `Source` `explain_back`, `ItemKey` from `ExplainBackKey`, profile and competency link resolved from the workspace like `quiz_miss`, `Title` = lesson title, `Description` = "Key points missed in your latest explanation.", `DueAt` = latest attempt `CreatedAt`, `StudyWorkspaceId`, `StudyLessonId`, `ExplainBackPromptId`, and `ExplainBackContent` from the stored prompt (`null` when the prompt text or model answer is blank or it has fewer than 2 key points).
- Order: `DueAt` ascending, then lesson id string ordinal, then prompt id ordinal.

**R6 — Complete an `explain_back` review item.**
- `POST /api/v1/review/complete` with `source: "explain_back"` follows the `quiz_miss` pattern: invalid key → existing 400 itemKey error; lesson missing, prompt not in the lesson, no attempt, or latest attempt not weak → `404 REVIEW_ITEM_NOT_FOUND`.
- When suppressed already, return the existing completion unchanged. Else upsert with `NextReviewAt = now + ReviewQueueRules.WeakReviewInterval`.
- Completion changes timing only. It never edits attempts, mastery, Proficiency or the learning plan.

**R7 — Lifecycle.**
- `AccountExportService` exports `studyExplainBackAttempts` (all columns, ordered by `CreatedAt`) next to `studyQuizAttempts`.
- Workspace delete, `DELETE /data` and account deletion remove attempts through the `study_lessons` and `users` cascades; `TestResetEndpoints` `TRUNCATE … study_workspaces … CASCADE` and `scripts/replay-tombstones.mjs` (`DELETE FROM study_workspaces`) cover them through the same cascades. Tests must prove each path leaves zero attempt rows.
- `scripts/replay-tombstones.test.mjs` asserts that the replay SQL still deletes `study_workspaces` and `review_completions` for the user (no new statement is needed).

**R8 — Web: save and history in `StudyExplainBack`.**
- Types in `web/src/lib/study/types.ts`: `StudyExplainBackAttemptView` matching R3 in camelCase.
- `StudyExplainBack` gains a required `lessonId: string` prop; `study-workspace.tsx` passes `lesson.id`.
- On mount and when `lessonId` changes, fetch the list once per lesson with `apiFetch`; group by `promptId`; ignore attempts whose prompt id is not shown. Ignore a late response for a previous `lessonId`.
- Under each prompt, after the key points are revealed, show a `Save attempt` button (`min-h-11`, accessible name `Save attempt for Lesson {n}, prompt {i}`). It is disabled when the trimmed explanation is empty or a save is in progress, and shows `Saving…` while pending.
- Save posts `{ promptId, explanation, checkedKeyPointIndexes }` with the checked indexes. On success: prepend the returned attempt to that prompt's history, show `role="status"` "Attempt saved.", keep the explanation and checks as they are. On failure: `role="alert"` with `userMessage(error, "Couldn't save your attempt. Try again.")`; the button stays enabled for retry.
- History per prompt: a toggle button `Past attempts ({count})` with `aria-expanded`, shown only when count > 0. Expanded list, newest first: Manila date via the existing date helper, `{checked} of {total} key points checked`, and the explanation as plain text. Under the list: "Self-checked practice. This is not a mastery score."
- List load failure shows `role="alert"` "Couldn't load past attempts." with a `Retry` button; saving still works.
- "Save as learning record" keeps its current behaviour and copy.

**R9 — Web: Today's Review.**
- `web/src/lib/review/types.ts`: `ReviewSourceCounts.explainBack?: number`, normalized with `toCount`, included in the total; summary text adds "1 explanation" / "{n} explanations"; source label `Explain it back`; `ReviewItemView` gains optional `explainBackPromptId` and `explainBackContent`.
- `review-queue-board.tsx`: for `explain_back` items with workspace and lesson ids, show an `Open lesson` link to `/study/{workspaceId}#study-lesson-{lessonId}` like `quiz_miss`.
- `review-recall-card.tsx`: for `explain_back` items with valid content, show the prompt, a `Reveal key points` toggle (`aria-expanded`), and when revealed the key points as a list and the model answer through `MarkdownView`. Invalid or missing content renders nothing. No writes from the card.
- `Mark reviewed` uses the existing completion flow unchanged.

**R10 — Tests.**
- Unit: `ReviewQueueRulesTests` for source, key canonicalization, prompt-id rule and six-list round-robin.
- Integration: save validation (each error, error collection, unknown lesson 404, other user's lesson 404), success shape, retention at 10, list order, malformed JSON read, two-user isolation, no AI/ledger/lesson/workspace writes; review due/not-due/suppression/re-due after a newer weak attempt/strong latest attempt not due/stale prompt skipped/counts/cap; completion 404 cases and upsert; lifecycle zero-row checks (workspace delete, `DELETE /data`, test reset); export contains the rows; migration test asserting table, constraints, index, FKs, widened source constraint, and an isolated `Down` that removes `explain_back` completions and restores the five-value constraint.
- Web: `study-explain-back.test.tsx` for load, grouping, late-response guard, save success/failure/retry, disabled states, history toggle and copy, load-failure retry, learning-record save unchanged; review types, board and recall-card tests for the new source.

**R11 — Docs.**
- `docs/API_SPEC.md` (two Study routes, review source, counts, item fields), `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql` (table, constraints, index, widened source constraint), `docs/PRODUCT_SPEC.md` (Study Explain it back and Today's Review), `docs/SECURITY_PRIVACY.md` (stored learner explanations, export and deletion).
- The integrator updates `DECISION_LOG.md`, `GLOSSARY.md` and the handoff table; the implementer lists the exact text needed.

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

## States

- Legacy lessons with `[]` or malformed `explain_back`: no prompts, no history fetch effect on rendering (component returns `null` as today), save returns 400 `promptId`.
- Lesson deleted while the page is open: save and list return 404; the UI shows the error message.
- Concurrent saves from two tabs: both rows are kept; retention trims to 10.
- Review: a strong newer attempt removes the item; a weak newer attempt after a completion makes it due again (`completedAt < latest attempt`).
- Dates use Asia/Manila only for display and `today`, as the existing queue does.
