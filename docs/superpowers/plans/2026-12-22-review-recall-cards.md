# Today's Review Active-Recall Cards Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Add in-place active-recall cards to `/review` without changing review scheduling: additive read-only `quizQuestion`/`prepBankContent` queue fields (no quiz answer keys), defensive web normalization, a shared `ReviewRecallCard` for quiz checks / Prep Bank reveal+rate+bookmark / Interview Drill progressive reveal+rating using existing endpoints, board queue refresh after rating changes remove due items, and docs/decision-log/handoff updates.

**Architecture:** Extend `ReviewItemView` with optional trailing `ReviewQuizQuestionView`/`ReviewPrepBankContentView` records populated in `ReviewQueueService` from already-loaded lesson quiz (prompt/options only) and Prep Bank catalog item. `normalizeReviewQueue` validates/trims optional fields. New client `ReviewRecallCard` splits into private quiz/prep_bank/drill panels with lazy progress loads, disclosure/ARIA state and epoch/mounted guards; `ReviewQueueBoard` adds an `onItemChanged` refetch callback and leaves `Mark reviewed`/Dashboard card untouched.

**Tech Stack:** .NET 10 Minimal APIs/EF Core read-only queue projection, xUnit v3 integration tests; Next.js client components, TypeScript, Vitest + React Testing Library, existing design tokens/MarkdownView. No schema, migration, new endpoint, package, AI or consent change.

**Spec:** `docs/superpowers/specs/2026-12-22-review-recall-cards-design.md`
**Branch:** feat/learning-top-10-round-2 (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(review-recall-cards): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/spec/requirement references in code comments or test names; imperative commit subjects <=72 chars; never push/deploy/merge; one task per commit with tests in the same commit; never weaken existing tests or suppress analyzer warnings; no new NuGet/npm packages.
- Backend: `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~ReviewQueueTests"` for targeted cycles; full `dotnet test -v:q` from root before the feature is done (about 15 minutes; if it backgrounds, wait for the notification and record real summary/exit code). Web: from `web/` `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- No new schema/migration/columns/endpoints/persisted data/AI/consent/budget/audit/logging; GET `/api/v1/review` stays read-only/user-scoped; quiz `correctOptionIndex`/`explanation`/selected/results/answers never in GET; Prep Bank `answerDraft`/`saved` never in GET; recall checks/ratings never create quiz attempts, never auto-complete `review_completions`, never change `ReviewQueueRules`/`Mark reviewed`/max-5/timing.
- Existing tests may be updated only for the deliberate additive review GET contract and new buttons/scoped queries, preserving all other assertions: `ReviewQueueTests.Quiz_misses_come_from_latest_attempt_only_and_omit_answers` (remove old `Prompt one`/`prompt`/`options` absence assertions, keep `Explanation one`/`correct`/`explanation`/email absence, add exact allowed shape/forbidden keys), `ReviewQueueTests.Prep_bank_due_items_...` (add content assertions, keep draft/saved absence), and any web queries broken by new recall buttons (scope without weakening).
- REQUIRES-HUMAN: none (no scheduling change; verify isolation, no answer-key leak, no logging). Files for review: `src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs`, `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs`, `web/src/lib/review/types.ts`, `web/src/components/review/review-recall-card.tsx`, `web/src/components/review/review-queue-board.tsx`, plus tests/docs.

## Review Focus

- Queue contract: `quizQuestion` has only `prompt`/`options` (read from stored quiz, never correct index/explanation), `prepBankContent` has only `modelAnswer`/`rubricSignal`/`source{title,publisher,url}`, non-applicable sources null, max-5/counts unchanged, GET writes nothing/user-scoped.
- Web normalization: valid/trimmed vs invalid (non-object/non-array/<2 options/blank strings) -> null without throwing; missing fields tolerated.
- Quiz recall: closed hides prompt/options; `Check answer` disabled until radio choice; exact `quiz-checks` POST; busy/disabled; Correct/Incorrect + `Correct answer:` + explanation; `Try again` reset/stale ignore; error keeps selection; no attempt/completion calls.
- Prep Bank recall: lazy GET once; loading/error/Retry/ready; saved state/pressed; reveal sections/MarkdownView/external source; PUTs preserve loaded `answerDraft`; active-rating click clears to null and triggers `onItemChanged` when non-`needs-practice`; bookmark does not refresh; errors keep state.
- Drill recall + board: catalog eligibility; prompt/key points/model outline progressive reveal and hiding key points resets outline; lazy drill-progress GET/error/Retry/ready; rating PUT + `onItemChanged` only non-`needs-practice`; board refetch removes no-longer-due item or shows load error without posting completion; `Mark reviewed`/Dashboard unchanged; docs/decision/roadmap/handoff accurate.

---

### Task 1: Add recall content to the review queue read model and integration tests

**Covers:** R1, R7 (integration)

**Files:**
- Modify: `src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs`
- Modify: `tests/InterviewCoach.IntegrationTests/Progress/ReviewQueueTests.cs`

- [ ] **Step 1: Update/add failing integration assertions** in `ReviewQueueTests.cs`:
  - In `Quiz_misses_come_from_latest_attempt_only_and_omit_answers` (uses `DefaultQuizJson` at line 30: `q1` prompt `"Prompt one"`, options `["A","B"]`, etc.): remove the obsolete absence assertions for `"Prompt one"` (line ~415), `"prompt"` (~417), `"options"` (~418); keep `Explanation one`, `correct`, `explanation`, and email absence. For each item assert `quizQuestion` exists and compare enumerated property names **sorted ordinal** (`actual.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)` equals `["options","prompt"]`, matching the existing test style; STJ emits declaration order `Prompt, Options`). Assert `prompt` equals `"Prompt one"`/`"Prompt two"` for `q1`/`q2` and `options` equals `["A","B"]` in order. Assert raw response does not contain exact quoted keys `"correctOptionIndex"`, `"explanation"`, `"selectedOptionIndex"`, `"results"`, `"answers"` and still excludes `Explanation one`/email (do not use a global `"correct"` key check beyond keeping existing line 419, which passes with the fixture).
  - Add a test `Review_queue_content_is_read_only_and_scoped_to_item_source` (or extend existing tests): seed a due quiz miss + Prep Bank needs-practice + drill needs-practice and learning-plan due item as needed; GET `/api/v1/review`; assert quiz item has `quizQuestion` object and `prepBankContent` null; prep_bank item has `prepBankContent` object with sorted keys `["modelAnswer","rubricSignal","source"]`, source sorted keys `["publisher","title","url"]`, values equal the resolved Prep Bank item, and `quizQuestion` null; learning_plan/drill items have both null; snapshot counts of `study_quiz_attempts`, `review_completions`, `prep_bank_progress`, `interview_drill_progress` before/after GET are equal (read-only). Ensure existing key-free no-consent test still passes.
  - In `Prep_bank_due_items_derive_only_from_needs_practice_and_resolve_current_bank`: add exact `prepBankContent` assertions for the first item against `expectedDotnet` (sorted keys, modelAnswer, rubricSignal, source sorted `["publisher","title","url"]` values); keep existing draft/saved/answerDraft absence assertions and ordering.
- [ ] **Step 2: Run failing filter** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~ReviewQueueTests"` (expect missing JSON properties/compile errors).
- [ ] **Step 3: Implement contract** in `ReviewQueueContracts.cs`:
  - Add `public sealed record ReviewQuizQuestionView(string Prompt, IReadOnlyList<string> Options);`
  - Add `public sealed record ReviewPrepBankSourceView(string Title, string Publisher, string Url);`
  - Add `public sealed record ReviewPrepBankContentView(string ModelAnswer, string RubricSignal, ReviewPrepBankSourceView Source);`
  - Extend `ReviewItemView` trailing parameters after `string? QuizQuestionId`: `ReviewQuizQuestionView? QuizQuestion = null, ReviewPrepBankContentView? PrepBankContent = null`. Keep all existing parameters/order.
- [ ] **Step 4: Populate in `ReviewQueueService.cs`**:
  - Extend the private `QuizMiss` record (bottom of file, fields `LessonId, WorkspaceId, Title, AttemptAt, QuestionIds`) with a trailing `IReadOnlyList<StoredStudyQuizQuestion> QuizQuestions` (type lives in `InterviewCoach.Application.Study`; add `using InterviewCoach.Application.Study;` or reference it explicitly; `StudyService.ReadQuiz` is already imported via `InterviewCoach.Infrastructure.Study` and returns this type).
  - In `BuildQuizMissItemsAsync`, inside the loop that currently does `var storedIds = StudyService.ReadQuiz(lesson.Quiz).Select(question => question.Id).ToHashSet(...)` (around line 246), compute `var storedQuestions = StudyService.ReadQuiz(lesson.Quiz);` once, derive `storedIds = storedQuestions.Select(question => question.Id).ToHashSet(StringComparer.Ordinal)`, and pass `storedQuestions` as the extra `QuizMiss` constructor argument. In the later item-building loop, for each `questionId` find `var question = miss.QuizQuestions.FirstOrDefault(row => row.Id == questionId);` and construct `ReviewQuizQuestionView? content = question is null || string.IsNullOrWhiteSpace(question.Prompt) || question.Options.Count < 2 ? null : new ReviewQuizQuestionView(question.Prompt, question.Options);` (never project `CorrectOptionIndex`/`Explanation` into the view; `Options` is already normalized/trimmed) and pass `content` as the `QuizQuestion` argument when creating the item's `ReviewItemView`.
  - In `BuildPrepBankItemsAsync`, pass `new ReviewPrepBankContentView(item.ModelAnswer, item.RubricSignal, new ReviewPrepBankSourceView(item.Source.Title, item.Source.Publisher, item.Source.Url))` as the `PrepBankContent` argument for each Prep Bank `ReviewItemView`.
  - `BuildLearningPlanItemsAsync`/`BuildDrillItemsAsync` leave the defaults null. No changes to `SelectSession`, counts, completions, queries, writes or logging.
- [ ] **Step 5: Run tests** `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~ReviewQueueTests"` (all pass) and `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~ReviewQueueRulesTests"`.
- [ ] **Step 6: Commit** `git add src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs tests/InterviewCoach.IntegrationTests/Progress/ReviewQueueTests.cs && git commit -m "feat(review): include bounded recall content in queue"`.

---

### Task 2: Defensive web review types and normalization

**Covers:** R2, R7 (types tests)

**Files:**
- Modify: `web/src/lib/review/types.ts`
- Add: `web/src/lib/review/types.test.ts`

- [ ] **Step 1: Write failing tests** in `web/src/lib/review/types.test.ts`:
  - Valid `ReviewQueueView` with quiz item `quizQuestion: { prompt: " Pick one ", options: [" A ", " B "] }` normalizes to `{ prompt: "Pick one", options: ["A", "B"] }`; valid prepBankContent with trimmed modelAnswer/rubricSignal/source fields normalizes trimmed and preserves all item fields/counts.
  - Invalid quizQuestion variants (null, undefined, non-object, blank prompt, non-array options, 1 option, blank/non-string option) become `quizQuestion: null`; invalid prepBankContent variants (null, blank modelAnswer/rubricSignal, missing/non-string source title/publisher/url) become `prepBankContent: null`; no throws; missing optional fields become null; existing queue normalization/counts/empty behavior assertions preserved.
- [ ] **Step 2: Run failing test** from `web/`: `npx vitest run src/lib/review/types.test.ts`.
- [ ] **Step 3: Implement** in `web/src/lib/review/types.ts`:
  - Add exported types `ReviewQuizQuestion = { prompt: string; options: string[] }`, `ReviewPrepBankSource = { title: string; publisher: string; url: string }`, `ReviewPrepBankContent = { modelAnswer: string; rubricSignal: string; source: ReviewPrepBankSource }`, and add `quizQuestion?: ReviewQuizQuestion | null; prepBankContent?: ReviewPrepBankContent | null` to `ReviewItemView` after `quizQuestionId`.
  - Add private `normalizeQuizQuestion(value: unknown): ReviewQuizQuestion | null` (object non-array; `prompt` string with non-empty trim -> trim; `options` Array with length >= 2 and each entry string with non-empty trim -> trimmed array; else null).
  - Add private `normalizePrepBankContent(value: unknown): ReviewPrepBankContent | null` (object non-array; modelAnswer/rubricSignal strings with non-empty trim -> trimmed; `source` object non-array with title/publisher/url strings non-empty trim -> trimmed source; else null).
  - In `normalizeReviewQueue`, instead of returning filtered items directly, map each accepted item to a copy: `{ ...item, quizQuestion: normalizeQuizQuestion((item as Record<string, unknown>).quizQuestion), prepBankContent: normalizePrepBankContent((item as Record<string, unknown>).prepBankContent) }` (preserve all existing fields exactly; `isReviewItem` still only requires source/itemKey/title/dueAt strings).
- [ ] **Step 4: Run tests** `npx vitest run src/lib/review/types.test.ts` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/lib/review/types.ts web/src/lib/review/types.test.ts && git commit -m "feat(review): normalize recall content fields"`.

---

### Task 3: `ReviewRecallCard` shell and quiz-miss recall

**Covers:** R3, R7 (quiz card tests)

**Files:**
- Add: `web/src/components/review/review-recall-card.tsx`
- Add: `web/src/components/review/review-recall-card.test.tsx`

- [ ] **Step 1: Write failing quiz tests** in `review-recall-card.test.tsx` (`// @vitest-environment jsdom`, mock `@/lib/api/client` `apiFetch`; helper `quizItem` with `studyLessonId: "lesson-1"`, `quizQuestionId: "q1"`, `quizQuestion: { prompt: "Which is safe?", options: ["Retry twice", "Make it idempotent"] }`, `source: "quiz_miss"`, key `"lesson-1:q1"`; `render(<ReviewRecallCard item={...} ariaSuffix="Lesson A q1" onItemChanged={spy} />)`):
  - Renders `Practice question` button with `aria-label="Practice question Lesson A q1"`, `aria-expanded="false"`, `aria-controls` target exists; closed body contains no prompt/options/correct answer.
  - Click opens (`Hide practice`, `aria-expanded="true"`) showing prompt (`Which is safe?`), two radios (`getByRole("radio", { name: "Retry twice" })`, etc.), `Check answer` button (`aria-label="Check answer Lesson A q1"`) disabled until selecting a radio; selecting enables; no correct answer/explanation shown yet.
  - Click Check calls exact `apiFetch("/api/v1/study-lessons/lesson-1/quiz-checks", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ questionId: "q1", selectedOptionIndex: 1 }) })`; busy shows `Checking…`, disables radios and buttons/`aria-busy`; deferred promise; resolve `{ questionId: "q1", selectedOptionIndex: 1, correctOptionIndex: 1, correct: true, explanation: "Repeats are safe." }` -> shows `Correct`, `Correct answer: Make it idempotent`, explanation; radios/check disabled; `Try again` (aria-label `Try again Lesson A q1`) resets selection/result/explanation (radios re-enabled, `Check answer` disabled, `Try again` gone). Repeat with incorrect result and `explanation: "  "` -> shows `Incorrect`, `Correct answer: Retry twice`, no explanation paragraph.
  - Failure rejects -> `role="alert"` with `Couldn't check the answer. Try again.`, selection preserved, radios/check enabled; retry works. `Try again` is only rendered after a result; the stale guard is tested by unmounting while a check is pending and resolving it afterward without errors/state updates (the same epoch guard covers any stale completion). Assert `spy` (`onItemChanged`) never called and `apiFetchMock` never called with `/quiz-attempts` or `/review/complete`.
  - Ineligible cases render no toggle: missing/invalid quizQuestion fields, blank studyLessonId/quizQuestionId, a `learning_plan` item, and a `quiz_miss` item with `quizQuestion: null` (do not use a valid drill item here because Task 5 makes drill items eligible).
- [ ] **Step 2: Run failing test** `npx vitest run src/components/review/review-recall-card.test.tsx`.
- [ ] **Step 3: Implement** `review-recall-card.tsx`:
  - `"use client"`; exports `ReviewRecallCard({ item, ariaSuffix, onItemChanged })`; eligibility guards (defensive trim checks for ids and quizQuestion prompt/non-empty >=2 options) then render private `QuizRecall` (prep_bank/drill branches added in later tasks; initially return null for those).
  - Private `QuizRecall` state: `open`, `selected: number | null`, `result: StudyQuizAnswerResultView | null`, `error: string | null`, `busy`; refs `epochRef`, `mountedRef` with `useEffect` cleanup setting mounted false and incrementing epoch (no setState in effect). `panelId = useId()`.
  - Toggle `<Button type="button" variant="outline" size="sm" className="min-h-11 w-full justify-center sm:w-auto">` with visible `Practice question`/`Hide practice`, `aria-label={`${open ? "Hide practice" : "Practice question"} ${ariaSuffix}`}`, `aria-expanded={open}`, `aria-controls={panelId}`, onClick toggles open.
  - `<div id={panelId} hidden={!open}>{open && (<section aria-label={`Recall practice for ${item.title}`} className="flex flex-col gap-3 border-t border-border pt-3">...)}</div>`.
  - Fieldset legend prompt; radios with `name={`quiz-recall-${panelId}`}`, value index, checked, disabled `busy || result !== null`, onChange setSelected(index). Check button disabled `selected === null || busy || result !== null`, visible `busy ? "Checking…" : "Check answer"`, `aria-label={`Check answer ${ariaSuffix}`}`, `aria-busy={busy}`. `checkAnswer` implements POST with epoch guard and `userMessage(caught, "Couldn't check the answer. Try again.")`; success sets result; finally clears busy only if current epoch.
  - Result rendering exactly per R3 (`role="status"` div, Correct/Incorrect, `Correct answer: ${options[result.correctOptionIndex] ?? ""}`, explanation only trimmed non-empty) and `Try again` button increments epoch/reset selected/result/error/busy. Error `<p role="alert" className="text-sm text-danger">{error}</p>`.
- [ ] **Step 4: Run tests** `npx vitest run src/components/review/review-recall-card.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/review/review-recall-card.tsx web/src/components/review/review-recall-card.test.tsx && git commit -m "feat(review): add quiz recall card"`.

---

### Task 4: Prep Bank recall panel

**Covers:** R4, R7 (Prep Bank card tests)

**Files:**
- Modify: `web/src/components/review/review-recall-card.tsx`
- Modify: `web/src/components/review/review-recall-card.test.tsx`

- [ ] **Step 1: Add failing Prep Bank tests** to `review-recall-card.test.tsx` (helper `prepBankItem` source `prep_bank`, `profileKey: "dotnet-backend-engineer"`, `itemKey: "dotnet-backend-engineer:dotnet.async-concurrency:junior:1"`, `prepBankContent: { modelAnswer: "Use retries safely.", rubricSignal: "Mentions idempotency.", source: { title: "RFC 9110", publisher: "IETF", url: "https://www.rfc-editor.org/rfc/rfc9110" } }`):
  - Before clicking expand, `apiFetchMock` not called. Click `Practice question ...` triggers exactly `apiFetch("/api/v1/prep-bank-progress")`; while pending shows `Loading saved practice progress.` (`role=status`) and rating/bookmark controls disabled. Resolve `[{ profileKey: "dotnet-backend-engineer", questionId: itemKey, rating: "needs-practice", answerDraft: "my draft", saved: true, updatedAt: "2026-12-20T00:00:00Z" }]` -> shows `Saved state: Needs review`, `Needs practice` pressed, `Saved` button pressed; reveal content not shown yet.
  - Click `Reveal model answer dotnet-backend-engineer...`/aria-label includes suffix -> sections `Model answer` (Markdown text `Use retries safely.`), `Rubric signal` (`Mentions idempotency.`), `Source` link `RFC 9110` href, `target="_blank"`, `rel="noopener noreferrer"`, sr-only `(opens in a new tab)`, publisher `IETF`; toggle closes content.
  - Click `Needs practice` (active) -> exact PUT `/api/v1/prep-bank-progress/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1` with `body: JSON.stringify({ rating: null, answerDraft: "my draft", saved: true })`; response `{ profileKey, questionId, rating: null, answerDraft: "my draft", saved: true, updatedAt: "2026-12-21T01:00:00Z" }` (must include `updatedAt` — `savePrepBankProgress`'s `parseEntry` rejects rows without a string `updatedAt`) -> UI shows `Saved state: Not practiced`, rating not pressed; `onItemChanged` called once. Repeat with `Got it` from loaded needs-practice -> body rating `"got-it"`, draft/saved preserved, response with rating `"got-it"` + `updatedAt`, `Saved state: Strong`, spy called. Bookmark: from the loaded saved-true fixture, clicking `Saved` sends PUT body `{ rating: "needs-practice", answerDraft: "my draft", saved: false }`, response with `saved: false` + `updatedAt`; button text flips to `Save question` and `aria-pressed=false`, spy NOT called; a separate unsaved fixture (`saved: false`) clicking `Save question` sends `saved: true` and flips to `Saved`, spy NOT called.
  - Rating failure rejects -> `role="alert"` `Couldn't save your rating. Try again.`, prior pressed/status remain, spy not called; bookmark failure -> `Couldn't update saved questions. Try again.`, state kept. Progress load failure -> `role="alert"` `Couldn't load saved practice progress. Try again.` + `Retry` (aria-label `Retry saved practice progress ...`), controls disabled; clicking Retry re-calls GET and transitions to ready on success. Missing/invalid content/profileKey renders nothing.
- [ ] **Step 2: Run failing tests** `npx vitest run src/components/review/review-recall-card.test.tsx`.
- [ ] **Step 3: Implement** private `PrepBankRecall` and eligibility guard in `review-recall-card.tsx`:
  - Imports `MarkdownView` from `@/components/markdown/markdown-view`, `loadPrepBankProgress`/`savePrepBankProgress` from `@/lib/prep-bank/progress`, `EMPTY_PREP_BANK_PROGRESS_ENTRY`/`prepBankStatusLabel` from `@/lib/prep-bank/types`, `userMessage` from `@/lib/api/errors`.
  - Keep toggle shell pattern (visible `Practice question`/`Hide practice`, aria-label includes suffix). Content only when open. State: `open`, `revealed`, `progressStatus` (`idle|loading|ready|error`), `entry: PrepBankProgressEntry | null`, `saving: "rating" | "saved" | null`, `actionError: { kind: "rating" | "saved"; message: string } | null`, refs `mountedRef`, `progressEpochRef`, `actionEpochRef`.
  - Toggle open triggers `void loadProgress()` only when `progressStatus === "idle"`; `loadProgress` guards with epoch, sets loading then ready with `progress[profileKey]?.[itemKey] ?? EMPTY_PREP_BANK_PROGRESS_ENTRY` or error status (`progressEpochRef` guard; no setState when unmounted).
  - Reveal button + content per R4 (separate `answerId = useId()`, content wrapper always mounted with `hidden={!revealed}`, sections only rendered when revealed; exact copy/classes like PrepBankPanel sections). `Reveal` label aria per R4.
  - Progress UI: loading/error/Retry/saved state per R4. Controls always rendered when open: rating pairs (`Needs practice` -> `needs-practice`, `Got it` -> `got-it`) + `Save question`/`Saved`; `disabled={progressStatus !== "ready" || saving !== null}`; handlers:
    - `saveRating(value)`: if not ready/entry missing/saving return; `nextRating = entry.rating === value ? null : value`; PUT via `savePrepBankProgress(profileKey, itemKey, { rating: nextRating, answerDraft: entry.answerDraft, saved: entry.saved })`; on success setEntry and if `nextRating !== "needs-practice"` call `onItemChanged?.()`; on failure set `{kind:"rating", message: userMessage(caught, "Couldn't save your rating. Try again.")}`; pending/finally epoch/mounted guarded.
    - `toggleSaved()`: PUT `{ rating: entry.rating, answerDraft: entry.answerDraft, saved: !entry.saved }`; on success setEntry (never call onItemChanged); on failure `Couldn't update saved questions. Try again.`.
    - Error `<p role="alert" className="text-sm text-danger">{actionError.message}</p>`.
- [ ] **Step 4: Run tests** `npx vitest run src/components/review/review-recall-card.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/review/review-recall-card.tsx web/src/components/review/review-recall-card.test.tsx && git commit -m "feat(review): add Prep Bank recall panel"`.

---

### Task 5: Interview Drill recall panel

**Covers:** R5, R7 (drill card tests)

**Files:**
- Modify: `web/src/components/review/review-recall-card.tsx`
- Modify: `web/src/components/review/review-recall-card.test.tsx`

- [ ] **Step 1: Add failing Drill tests** to `review-recall-card.test.tsx` (helper `drillItem` source `drill`, `profileKey: "ai-engineer"`, `drillId: "ai-rag-retrieval-quality"`, `itemKey: "ai-engineer:ai-rag-retrieval-quality"`; real catalog drill title `A confidently wrong RAG answer`):
  - Closed hides prompt/key points/model outline; no API call before open. Open shows the real drill prompt text, `Reveal key points` button, and rating buttons (`Needs more practice`, `Solid`, `Strong`) disabled while lazy `GET /api/v1/interview-drill-progress` loads; shows `Loading saved drill progress.`; resolve rows with `{ profileKey: "ai-engineer", drillId: "ai-rag-retrieval-quality", competencyKey: "ai.retrieval-search", rating: "needs-practice", updatedAt: "2026-12-20T00:00:00Z" }` -> shows `Saved rating: Needs more practice`, `Needs more practice` pressed, rating enabled.
  - Click `Reveal key points ai-engineer...`/suffix -> `Key points` section with catalog key point texts; model outline section not in DOM. Click `Reveal model outline ...` -> `Model outline` section rendered (heading + markdown text/key snippet) and follow-up text when present. Click `Hide key points ...` -> removes key points and model outline sections and removes the model-outline button; clicking `Reveal key points` again shows key points and the `Reveal model outline` button closed (`aria-expanded=false`, no outline).
  - Click `Solid ...` -> exact PUT `/api/v1/interview-drill-progress/ai-engineer/ai-rag-retrieval-quality` body `JSON.stringify({ rating: "solid" })`; response `{ ... rating: "solid", updatedAt: ... }`; UI `Solid` pressed, `Saved rating: Solid`, `onItemChanged` called once. In separate render with loaded needs-practice, click `Needs more practice` -> PUT body rating `needs-practice`, state stays, `onItemChanged` NOT called. Failure -> `role="alert"` `Couldn't save your rating. Try again.`, prior pressed/status kept, spy not called. Progress load failure -> alert `Couldn't load saved drill progress. Try again.` + `Retry` aria-label `Retry saved drill progress ...`, buttons disabled; Retry reloads to ready. Unknown drill id / missing profileKey or drillId renders empty container.
- [ ] **Step 2: Run failing tests** `npx vitest run src/components/review/review-recall-card.test.tsx`.
- [ ] **Step 3: Implement** private `DrillRecall` and eligibility in `review-recall-card.tsx`:
  - Import `MarkdownView`, `drillRatingOption`, `drillRatingOptions`, `drillsForProfile`, `loadDrillProgress`, `saveDrillRating`, `userMessage`. `ReviewRecallCard` branch for source `drill`: require non-empty `item.profileKey`/`item.drillId`, find drill via `drillsForProfile(item.profileKey).find(d => d.id === item.drillId)`; if absent return null. Pass resolved `drill`, `profileKey`, `drillId` to `DrillRecall`.
  - Toggle shell as R3; panel state `open`, `showPoints`, `showOutline`, `progressStatus`, `entry: DrillProgressEntry | null`, `saving`, `actionError`, refs epoch/mounted; lazy `loadProgress` on first open via `loadDrillProgress()` with `progress[profileKey]?.[drillId] ?? null`, loading/error/Retry copy per R5.
  - Open panel shows `<p>{drill.prompt}</p>`; rating controls render whenever open per R5 `drillRatingOptions` buttons with pressed/disabled/aria-label, `rate(option.value)` PUT via `saveDrillRating`, setEntry, call `onItemChanged?.()` only when `value !== "needs-practice"`, error mapping, pending/finally guards.
  - Progressive reveal: `Reveal key points` button toggles `showPoints`; hiding points executes `{ setShowPoints(false); setShowOutline(false); }`; key points section rendered only when `showPoints`; model-outline button rendered only when `showPoints` and toggles `showOutline`; model outline section rendered only when `showPoints && showOutline` with `<MarkdownView markdown={drill.modelAnswer} />` and `drill.followUp` paragraph when non-empty. Use `useId()` ids for controlled wrappers with `hidden={!...}` or conditional content (ensure hidden content absent from DOM when closed).
  - Progress ready text exact `Saved rating: {drillRatingOption(entry.rating).label}` or `Not rated yet.`.
- [ ] **Step 4: Run tests** `npx vitest run src/components/review/review-recall-card.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/review/review-recall-card.tsx web/src/components/review/review-recall-card.test.tsx && git commit -m "feat(review): add Interview Drill recall panel"`.

---

### Task 6: Board integration, queue refresh and board tests

**Covers:** R6, R7 (board tests)

**Files:**
- Modify: `web/src/components/review/review-queue-board.tsx`
- Modify: `web/src/components/review/review-queue-board.test.tsx`

- [ ] **Step 1: Add failing board tests** in `review-queue-board.test.tsx`:
  - Extend `quizItem` fixture with valid `quizQuestion` prompt/options (if needed by new tests only; keep existing no-content behavior test by overriding `quizQuestion: null` where it asserts absence? Existing `links quiz lessons and drills without exposing answer content` still should pass with closed card; ensure closed content absent). Extend/add `prepBankContent` on a prepBank fixture helper.
  - Add test: eligible quiz/drill/prep_bank items render recall toggle buttons (`Practice question ...` with aria-labels including suffix), learning_plan item renders none; expanding a quiz item shows its prompt/options and does not change counts/Mark reviewed; assert `apiFetchMock` not called for GET progress/quiz-check before interactions.
  - Add test: Prep Bank rating change triggers queue refetch: seed prepBank item with content; mock `apiFetch` by URL/method: GET `/api/v1/prep-bank-progress` -> `[]`, PUT `/api/v1/prep-bank-progress/...` -> entry `{ rating: "got-it", answerDraft: null, saved: false, updatedAt: ... }` mapped response, GET `/api/v1/review` -> empty queue (counts 0) when called after PUT; expand, click `Got it`, assert PUT body, await empty copy `Nothing due today.`, assert never called `/api/v1/review/complete`. Variant: refetch GET rejects -> shows `Couldn't load today's review. Try again.` + `Retry`; no completion POST.
  - Keep existing Mark reviewed tests unchanged and passing; if new button/toggle names make any unscoped query ambiguous, scope/preserve assertions (do not weaken). Add assertion that `Mark reviewed` still only posts completion for a quiz item with recall card and doesn't add attempt rows/calls.
- [ ] **Step 2: Run failing tests** `npx vitest run src/components/review/review-queue-board.test.tsx`.
- [ ] **Step 3: Implement** in `review-queue-board.tsx`:
  - Import `ReviewRecallCard` from `./review-recall-card`.
  - Add `const refreshQueue = async () => { const requestId = ++loadRequestRef.current; try { const next = await apiFetch<ReviewQueueView>("/api/v1/review"); if (!mountedRef.current || loadRequestRef.current !== requestId) return; setQueue(normalizeReviewQueue(next)); } catch { if (!mountedRef.current || loadRequestRef.current !== requestId) return; setQueue(null); } };` (do not modify `completionRequestRef`/announcement; failure sets queue null like existing load error).
  - Inside each item `<li>`, after the existing action row `<div className="flex flex-wrap items-center gap-2">...</div>`, render `<ReviewRecallCard key={`${key}:recall`} item={item} ariaSuffix={suffix} onItemChanged={() => { void refreshQueue(); }} />` (component returns null for unsupported).
  - Ensure existing loading/empty/error/completion/refetch behavior and copy remain identical.
- [ ] **Step 4: Run tests** `npx vitest run src/components/review/review-queue-board.test.tsx src/components/review/review-recall-card.test.tsx src/lib/review/types.test.ts src/app/\(app\)/review/review-page.test.tsx src/components/review/review-queue-card.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/review/review-queue-board.tsx web/src/components/review/review-queue-board.test.tsx && git commit -m "feat(review): wire recall cards into review board"`.

---

### Task 7: Documentation, decision log, handoff row and full gates

**Covers:** R8, R1–R7 verification

**Files:**
- Modify: `docs/API_SPEC.md`
- Modify: `docs/PRODUCT_SPEC.md`
- Modify: `docs/DESIGN_SYSTEM.md`
- Modify: `docs/SECURITY_PRIVACY.md`
- Modify: `GLOSSARY.md`
- Modify: `docs/DECISION_LOG.md`
- Modify: `docs/ROADMAP.md`
- Modify: `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`

- [ ] **Step 1: Update docs**:
  - `docs/API_SPEC.md`: update the review GET item shape at ~line 326 (currently lists `{ source, itemKey, ..., quizQuestionId }` without the new fields) and replace the contradictory sentences at ~lines 329 and 339 to describe additive review GET item `quizQuestion: { prompt, options }` (only for quiz_miss, never correctOptionIndex/explanation/selected/results/answers) and `prepBankContent: { modelAnswer, rubricSignal, source: { title, publisher, url } }` (only for prep_bank, never answerDraft/saved); null for other sources; counts/cap/today/nextReviewAt/completion contract unchanged; recall uses existing quiz-checks/prep-bank-progress/interview-drill-progress; read-only/user-scoped/no writes/no logging.
  - `docs/PRODUCT_SPEC.md` ~line 189: update Today's Review quiz-miss copy to allow prompt/options in-place recall while never answers/explanations/answer keys and no quiz attempt created.
  - `docs/DESIGN_SYSTEM.md` Review section: add recall card toggle (`Practice question`/`Hide practice`, aria-expanded/controls, suffix labels), quiz options/feedback/Try again, Prep Bank reveal/model answer/rubric signal/source/saved state/rating/bookmark + board refresh on due-state change, drill progressive key-points/model-outline reveal (hide key points collapses outline) and rating controls; loading/error/Retry copy; Dashboard remains compact summary.
  - `docs/SECURITY_PRIVACY.md`: note review GET exposes Prep Bank model answer/rubric signal/source and quiz prompt/options only for the signed-in user's due items, never answer keys/explanations/drafts/flags; no content/PII logging; no new persisted data; all endpoints user-scoped.
  - `GLOSSARY.md` `Today's Review`: mention in-place key-free recall practice (quiz non-persisting checks, Prep Bank reveal/rating/bookmark, Drill progressive reveal/rating) and that it remains timing data/not mastery or Proficiency evidence.
  - `docs/DECISION_LOG.md`: append `| D-110 | Today's Review active-recall cards | ... |` after D-109; bump header to `**Version:** 2.20.0 | **Date:** 22 December 2026`; record additive queue content, no answer keys/drafts, shared recall card + board refresh after rating changes, no scheduling/schema/AI/consent changes, verification boundaries.
  - `docs/ROADMAP.md`: add `## Phase 22 - Today's Review active-recall cards (Done)` after Phase 21 before `## Later (not MVP)` with checked bullets for queue content, recall card (quiz/prep/drill), board refresh, tests/docs.
  - `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`: add Order 3 / #5 row with actual spec review rounds (2 rounds, 0/0) and plan rounds from `git log --oneline -- docs/superpowers/plans/2026-12-22-review-recall-cards.md`, actual commit hashes, code review result (fill after review; use follow-up commit if needed), real full-gate counts (`dotnet test -v:q`, `npm test`, tsc/lint/build) and risks; no invented numbers.
- [ ] **Step 2: Run full gates**:
  - Root: `dotnet test -v:q` (about 15 minutes; if it moves to background, wait for its notification and copy the real summary/exit code; never claim without output).
  - `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
  - Verify `git diff --name-only $(git merge-base main HEAD)..HEAD` contains no migration/schema/package/AI/consent files for this feature beyond the listed backend contracts/service/tests; `rg -n "correctOptionIndex|explanation" src/InterviewCoach.Application/Progress/ReviewQueueContracts.cs` no match; raw GET review quiz item excludes forbidden keys per integration tests; no new write statements in `ReviewQueueService.GetAsync` path.
- [ ] **Step 3: Commit** `git add docs/API_SPEC.md docs/PRODUCT_SPEC.md docs/DESIGN_SYSTEM.md docs/SECURITY_PRIVACY.md GLOSSARY.md docs/DECISION_LOG.md docs/ROADMAP.md docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md && git commit -m "docs(review): document active-recall cards"`; add follow-up docs commit if handoff row needs its own hash/review status.
